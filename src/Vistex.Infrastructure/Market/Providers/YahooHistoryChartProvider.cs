using System.Net.Http.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Logging;
using Vistex.Application.Market.Catalog;
using Vistex.Application.Market.Dtos;
using Vistex.Application.Market.Interfaces;

namespace Vistex.Infrastructure.Market.Providers;

/// <summary>
/// Catalog asset chart history via Yahoo Finance closes (equity / FX / BIST / commodities).
/// Accuracy rules: only real Yahoo close prints; skip null/non-positive bars; never interpolate.
/// If Yahoo has no series for a symbol, returns null (chart unavailable beats fake data).
/// </summary>
public sealed class YahooHistoryChartProvider(
    HttpClient httpClient,
    ILogger<YahooHistoryChartProvider> logger) : IMarketHistoryChartProvider
{
    public async Task<ChartResultDto?> GetChartAsync(
        string symbol,
        int days,
        CancellationToken cancellationToken = default)
    {
        var upper = symbol.Trim().ToUpperInvariant();
        var asset = AssetCatalog.All.FirstOrDefault(a =>
            a.Symbol.Equals(upper, StringComparison.OrdinalIgnoreCase));
        if (asset is null || !YahooSymbolMap.TryGetYahooSymbol(asset, out var yahooSymbol))
        {
            return null;
        }

        var (interval, range) = ResolveWindow(days);
        var path =
            $"v8/finance/chart/{Uri.EscapeDataString(yahooSymbol)}" +
            $"?interval={Uri.EscapeDataString(interval)}" +
            $"&range={Uri.EscapeDataString(range)}" +
            "&includePrePost=false";

        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, path);
            using var response = await httpClient.SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                logger.LogDebug(
                    "Yahoo history HTTP {Status} for {Symbol}→{Yahoo} {Days}d",
                    (int)response.StatusCode,
                    upper,
                    yahooSymbol,
                    days);
                return null;
            }

            var payload = await response.Content.ReadFromJsonAsync<YahooChartResponse>(
                cancellationToken: cancellationToken);
            var result = payload?.Chart?.Result?.FirstOrDefault();
            var timestamps = result?.Timestamp;
            var closes = result?.Indicators?.Quote?.FirstOrDefault()?.Close;
            if (timestamps is null || closes is null || timestamps.Count == 0)
            {
                return null;
            }

            var count = Math.Min(timestamps.Count, closes.Count);
            var points = new List<ChartPointDto>(count);
            for (var i = 0; i < count; i++)
            {
                var close = closes[i];
                // Skip holes — Yahoo pads some sessions with null; do not invent values.
                if (close is null or <= 0)
                {
                    continue;
                }

                points.Add(new ChartPointDto(timestamps[i] * 1000L, close.Value));
            }

            return points.Count == 0
                ? null
                : new ChartResultDto(upper, days, points);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Yahoo history failed for {Symbol}→{Yahoo} {Days}d", upper, yahooSymbol, days);
            return null;
        }
    }

    private static (string Interval, string Range) ResolveWindow(int days)
        => days switch
        {
            <= 1 => ("5m", "1d"),
            <= 7 => ("1h", "7d"),
            <= 30 => ("1d", "1mo"),
            <= 90 => ("1d", "3mo"),
            _ => ("1d", "1y"),
        };

    private sealed class YahooChartResponse
    {
        [JsonPropertyName("chart")]
        public YahooChartEnvelope? Chart { get; init; }
    }

    private sealed class YahooChartEnvelope
    {
        [JsonPropertyName("result")]
        public List<YahooChartResult>? Result { get; init; }
    }

    private sealed class YahooChartResult
    {
        [JsonPropertyName("timestamp")]
        public List<long>? Timestamp { get; init; }

        [JsonPropertyName("indicators")]
        public YahooIndicators? Indicators { get; init; }
    }

    private sealed class YahooIndicators
    {
        [JsonPropertyName("quote")]
        public List<YahooQuoteSeries>? Quote { get; init; }
    }

    private sealed class YahooQuoteSeries
    {
        [JsonPropertyName("close")]
        public List<decimal?>? Close { get; init; }
    }
}
