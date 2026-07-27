using System.Net.Http.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Vistex.Application.Market.Catalog;
using Vistex.Application.Market.Interfaces;
using Vistex.Application.Market.Models;
using Vistex.Domain.Enums;
using Vistex.Infrastructure.Options;

namespace Vistex.Infrastructure.Market.Providers;

/// <summary>
/// US equity quotes via Finnhub REST (used for DB snapshots; live ticks use WebSocket worker).
/// </summary>
public sealed class FinnhubEquityProvider(
    HttpClient httpClient,
    IOptions<FinnhubOptions> options,
    ILogger<FinnhubEquityProvider> logger) : IMarketPriceProvider
{
    public string Name => "finnhub:equities";

    public async Task<IReadOnlyList<ExternalPriceQuote>> FetchAsync(
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(options.Value.ApiKey))
        {
            throw new InvalidOperationException("Finnhub API key is not configured.");
        }

        var equities = AssetCatalog.All
            .Where(a => a.Type == AssetType.Equity)
            .ToList();

        var results = new List<ExternalPriceQuote>(equities.Count);

        foreach (var asset in equities)
        {
            try
            {
                var finnhubSymbol = FinnhubSymbolMapper.ToFinnhub(asset.Symbol);
                var quote = await GetQuoteAsync(finnhubSymbol, cancellationToken);
                if (quote is null)
                {
                    continue;
                }

                results.Add(new ExternalPriceQuote(
                    asset.Symbol,
                    quote.Current,
                    quote.QuotedAt,
                    $"{Name}:{finnhubSymbol}",
                    quote.Change,
                    quote.ChangePercent));
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogWarning(ex, "Finnhub quote failed for {Symbol}", asset.Symbol);
            }

            // Stay under free-tier 60 calls/min when refreshing all symbols.
            await Task.Delay(1050, cancellationToken);
        }

        if (results.Count == 0)
        {
            throw new InvalidOperationException("Finnhub returned no usable equity quotes.");
        }

        return results;
    }

    private async Task<FinnhubQuotePayload?> GetQuoteAsync(
        string finnhubSymbol,
        CancellationToken cancellationToken)
    {
        var path =
            $"api/v1/quote?symbol={Uri.EscapeDataString(finnhubSymbol)}&token={Uri.EscapeDataString(options.Value.ApiKey)}";

        var payload = await httpClient.GetFromJsonAsync<FinnhubQuoteResponse>(path, cancellationToken);
        if (payload is null || payload.Current <= 0)
        {
            return null;
        }

        var quotedAt = payload.Timestamp is > 0
            ? DateTimeOffset.FromUnixTimeSeconds(payload.Timestamp.Value)
            : DateTimeOffset.UtcNow;

        return new FinnhubQuotePayload(
            payload.Current,
            quotedAt,
            payload.Change,
            payload.ChangePercent);
    }

    private sealed record FinnhubQuotePayload(
        decimal Current,
        DateTimeOffset QuotedAt,
        decimal? Change,
        decimal? ChangePercent);

    private sealed class FinnhubQuoteResponse
    {
        [JsonPropertyName("c")]
        public decimal Current { get; init; }

        [JsonPropertyName("d")]
        public decimal? Change { get; init; }

        [JsonPropertyName("dp")]
        public decimal? ChangePercent { get; init; }

        [JsonPropertyName("t")]
        public long? Timestamp { get; init; }
    }
}
