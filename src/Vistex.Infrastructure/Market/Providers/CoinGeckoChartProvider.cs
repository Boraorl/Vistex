using System.Net.Http.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Options;
using Vistex.Application.Market.Dtos;
using Vistex.Application.Market.Interfaces;
using Vistex.Infrastructure.Options;

namespace Vistex.Infrastructure.Market.Providers;

/// <summary>
/// Fetches historical price series for crypto assets from CoinGecko's free
/// market_chart endpoint. Granularity is decided by CoinGecko based on the
/// requested range (roughly 5-min for 1 day, hourly for up to 90 days, daily
/// beyond that) — good enough for a simple line/area chart.
/// </summary>
public sealed class CoinGeckoChartProvider(
    HttpClient httpClient,
    IOptions<CoinGeckoOptions> options) : ICryptoChartProvider
{
    public async Task<ChartResultDto?> GetChartAsync(
        string symbol,
        int days,
        CancellationToken cancellationToken = default)
    {
        if (!CoinGeckoSymbolMap.TryGetCoinGeckoId(symbol, out var coinGeckoId))
        {
            return null;
        }

        var path = $"api/v3/coins/{coinGeckoId}/market_chart?vs_currency=usd&days={days}";

        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        var apiKey = options.Value.ApiKey;
        if (!string.IsNullOrWhiteSpace(apiKey))
        {
            request.Headers.TryAddWithoutValidation("x-cg-demo-api-key", apiKey);
        }

        using var response = await httpClient.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();

        var payload = await response.Content.ReadFromJsonAsync<MarketChartResponse>(
            cancellationToken: cancellationToken);

        var rawPoints = payload?.Prices ?? [];
        var points = new List<ChartPointDto>(rawPoints.Count);

        foreach (var pair in rawPoints)
        {
            if (pair.Length < 2)
            {
                continue;
            }

            points.Add(new ChartPointDto((long)pair[0], pair[1]));
        }

        return new ChartResultDto(symbol.ToUpperInvariant(), days, points);
    }

    private sealed class MarketChartResponse
    {
        [JsonPropertyName("prices")]
        public List<decimal[]>? Prices { get; init; }
    }
}
