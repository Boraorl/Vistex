using System.Globalization;
using System.Net;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Vistex.Application.Market.Models;
using Vistex.Infrastructure.Options;

namespace Vistex.Infrastructure.Market.Providers;

/// <summary>
/// Process-wide gate: all Twelve Data providers share one API key / RPM / daily budget.
/// </summary>
internal static class TwelveDataRateGate
{
    private static readonly SemaphoreSlim Mutex = new(1, 1);
    private static DateTimeOffset _nextAllowedUtc = DateTimeOffset.MinValue;

    public static async Task WaitTurnAsync(TimeSpan minGap, CancellationToken cancellationToken)
    {
        await Mutex.WaitAsync(cancellationToken);
        try
        {
            var wait = _nextAllowedUtc - DateTimeOffset.UtcNow;
            // Don't park the market worker for hours (daily credit cooldown) — fail fast.
            if (wait > TimeSpan.FromMinutes(2))
            {
                throw new InvalidOperationException(
                    $"Twelve Data cooling down for {wait.TotalMinutes:F0}m (rate/credit limit).");
            }

            if (wait > TimeSpan.Zero)
            {
                await Task.Delay(wait, cancellationToken);
            }

            _nextAllowedUtc = DateTimeOffset.UtcNow + minGap;
        }
        finally
        {
            Mutex.Release();
        }
    }

    public static void BackOff(TimeSpan duration)
    {
        var until = DateTimeOffset.UtcNow + duration;
        if (until > _nextAllowedUtc)
        {
            _nextAllowedUtc = until;
        }
    }
}

internal static class TwelveDataQuoteClient
{
    /// <summary>Keep batches small — large comma lists frequently exceed HttpClient timeouts on Basic.</summary>
    private const int BatchSize = 8;

    public static async Task<IReadOnlyList<ExternalPriceQuote>> FetchQuotesAsync(
        HttpClient httpClient,
        IOptions<TwelveDataOptions> options,
        IReadOnlyList<(string TwelveSymbol, string VistexSymbol)> mappings,
        string providerName,
        ILogger logger,
        CancellationToken cancellationToken)
    {
        var apiKey = options.Value.ApiKey;
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            throw new InvalidOperationException("Twelve Data API key is not configured.");
        }

        if (mappings.Count == 0)
        {
            return [];
        }

        var results = new List<ExternalPriceQuote>(mappings.Count);
        var maxRpm = Math.Max(1, options.Value.MaxRequestsPerMinute);
        var gap = TimeSpan.FromMilliseconds(Math.Ceiling(60_000.0 / maxRpm));

        for (var offset = 0; offset < mappings.Count; offset += BatchSize)
        {
            var batch = mappings.Skip(offset).Take(BatchSize).ToList();
            var batchQuotes = await FetchBatchAsync(
                httpClient, apiKey, batch, providerName, gap, logger, cancellationToken);
            results.AddRange(batchQuotes);
        }

        if (results.Count == 0)
        {
            throw new InvalidOperationException($"Twelve Data returned no usable quotes for {providerName}.");
        }

        return results;
    }

    private static async Task<IReadOnlyList<ExternalPriceQuote>> FetchBatchAsync(
        HttpClient httpClient,
        string apiKey,
        IReadOnlyList<(string TwelveSymbol, string VistexSymbol)> batch,
        string providerName,
        TimeSpan minGap,
        ILogger logger,
        CancellationToken cancellationToken)
    {
        await TwelveDataRateGate.WaitTurnAsync(minGap, cancellationToken);

        // Encode each symbol; keep commas as list separators (do not escape the join).
        var symbols = string.Join(',', batch.Select(m => Uri.EscapeDataString(m.TwelveSymbol)));
        var path = $"quote?symbol={symbols}&apikey={Uri.EscapeDataString(apiKey)}";

        using var response = await httpClient.GetAsync(path, cancellationToken);
        if (response.StatusCode == HttpStatusCode.TooManyRequests)
        {
            var body = await response.Content.ReadAsStringAsync(cancellationToken);
            // Daily credit exhaustion usually needs hours; minute RPM needs ~60s.
            var looksDaily = body.Contains("credit", StringComparison.OrdinalIgnoreCase)
                             || body.Contains("limit", StringComparison.OrdinalIgnoreCase)
                             || body.Contains("quota", StringComparison.OrdinalIgnoreCase);
            TwelveDataRateGate.BackOff(looksDaily ? TimeSpan.FromHours(1) : TimeSpan.FromMinutes(1));
            logger.LogWarning(
                "Twelve Data 429 for {Provider} (backing off). Body: {Body}",
                providerName,
                Truncate(body, 240));
            throw new InvalidOperationException(
                $"Twelve Data rate/credit limit (429) for {providerName}: {Truncate(body, 160)}");
        }

        if (!response.IsSuccessStatusCode)
        {
            var body = await response.Content.ReadAsStringAsync(cancellationToken);
            throw new InvalidOperationException(
                $"Twelve Data {(int)response.StatusCode} for {providerName}: {Truncate(body, 160)}");
        }

        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);

        if (doc.RootElement.TryGetProperty("status", out var status)
            && status.GetString() == "error")
        {
            var message = doc.RootElement.TryGetProperty("message", out var msg)
                ? msg.GetString()
                : "Unknown Twelve Data error";
            throw new InvalidOperationException(message);
        }

        var results = new List<ExternalPriceQuote>(batch.Count);
        foreach (var mapping in batch)
        {
            if (!TryGetQuoteElement(doc.RootElement, mapping.TwelveSymbol, out var quoteEl))
            {
                logger.LogWarning("Twelve Data missing quote for {Symbol}", mapping.TwelveSymbol);
                continue;
            }

            if (!TryParseQuote(quoteEl, mapping.VistexSymbol, $"{providerName}:{mapping.TwelveSymbol}", out var quote))
            {
                continue;
            }

            results.Add(quote);
        }

        return results;
    }

    private static string Truncate(string? value, int max)
    {
        if (string.IsNullOrEmpty(value))
        {
            return string.Empty;
        }

        return value.Length <= max ? value : value[..max];
    }

    private static bool TryGetQuoteElement(JsonElement root, string twelveSymbol, out JsonElement quoteEl)
    {
        // Single symbol: fields at root. Multi: one property per symbol.
        if (root.TryGetProperty(twelveSymbol, out quoteEl))
        {
            return true;
        }

        if (root.TryGetProperty("symbol", out var sym)
            && string.Equals(sym.GetString(), twelveSymbol, StringComparison.OrdinalIgnoreCase))
        {
            quoteEl = root;
            return true;
        }

        quoteEl = default;
        return false;
    }

    private static bool TryParseQuote(
        JsonElement el,
        string vistexSymbol,
        string source,
        out ExternalPriceQuote quote)
    {
        quote = null!;
        var price = ReadDecimal(el, "close")
                    ?? ReadDecimal(el, "price")
                    ?? ReadDecimal(el, "last");

        if (price is not > 0)
        {
            return false;
        }

        decimal? changePercent = ReadDecimal(el, "percent_change");
        decimal? change = ReadDecimal(el, "change");
        if (change is null && changePercent is not null)
        {
            change = price * (changePercent.Value / 100m);
        }

        var quotedAt = DateTimeOffset.UtcNow;
        if (el.TryGetProperty("timestamp", out var tsEl) && tsEl.TryGetInt64(out var unix))
        {
            quotedAt = DateTimeOffset.FromUnixTimeSeconds(unix);
        }

        quote = new ExternalPriceQuote(
            vistexSymbol,
            price.Value,
            quotedAt,
            source,
            change,
            changePercent);

        return true;
    }

    private static decimal? ReadDecimal(JsonElement el, string name)
    {
        if (!el.TryGetProperty(name, out var prop))
        {
            return null;
        }

        if (prop.ValueKind == JsonValueKind.Number && prop.TryGetDecimal(out var num))
        {
            return num;
        }

        if (prop.ValueKind == JsonValueKind.String
            && decimal.TryParse(prop.GetString(), NumberStyles.Any, CultureInfo.InvariantCulture, out num))
        {
            return num;
        }

        return null;
    }
}

internal static class TwelveDataSymbolMaps
{
    public static IReadOnlyList<(string Twelve, string Vistex)> ForexFromCatalog()
        => Vistex.Application.Market.Catalog.AssetCatalog.All
            .Where(a => a.Type == Vistex.Domain.Enums.AssetType.Forex)
            .Select(a => ($"{a.BaseCurrency}/TRY", a.Symbol))
            .ToList();

    public static IReadOnlyList<(string Twelve, string Vistex)> BistFromCatalog()
        => Vistex.Application.Market.Catalog.AssetCatalog.All
            .Where(a => a.Type == Vistex.Domain.Enums.AssetType.Bist)
            .Select(a => ($"{a.Symbol}:XIST", a.Symbol))
            .ToList();

    public static readonly (string Twelve, string Vistex)[] Commodities =
    [
        ("XAU/USD", "XAUUSD"),
        ("XAG/USD", "XAGUSD"),
        ("WTI/USD", "WTIUSD"),
        ("BRENT/USD", "BRENTUSD"),
        ("NG/USD", "NGUSD"),
        ("HG/USD", "HGUSD"),
        ("PL/USD", "PLUSD"),
        ("PA/USD", "PAUSD"),
        ("HO/USD", "HOUSD"),
        ("ZW/USD", "WHEATUSD"),
        ("ZC/USD", "CORNUSD"),
        ("ZS/USD", "SOYUSD"),
        ("KC/USD", "COFFEEUSD"),
        ("CT/USD", "COTTONUSD"),
        ("SB/USD", "SUGARUSD")
    ];
}
