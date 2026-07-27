using System.Net.Http.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Options;
using Vistex.Application.Market.Interfaces;
using Vistex.Application.Market.Models;
using Vistex.Infrastructure.Options;

namespace Vistex.Infrastructure.Market.Providers;

public sealed class CoinGeckoCryptoProvider(
    HttpClient httpClient,
    IOptions<CoinGeckoOptions> options) : IMarketPriceProvider
{
    private static readonly (string CoinGeckoId, string Symbol)[] Coins = CoinGeckoSymbolMap.Coins;

    public string Name => "coingecko";

    public async Task<IReadOnlyList<ExternalPriceQuote>> FetchAsync(
        CancellationToken cancellationToken = default)
    {
        var ids = string.Join(',', Coins.Select(c => c.CoinGeckoId));
        var path =
            $"api/v3/simple/price?ids={ids}&vs_currencies=usd&include_24hr_change=true";

        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        var apiKey = options.Value.ApiKey;
        if (!string.IsNullOrWhiteSpace(apiKey))
        {
            request.Headers.TryAddWithoutValidation("x-cg-demo-api-key", apiKey);
        }

        using var response = await httpClient.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();

        var payload = await response.Content.ReadFromJsonAsync<Dictionary<string, CoinGeckoPrice>>(
            cancellationToken: cancellationToken)
            ?? throw new InvalidOperationException("Empty CoinGecko response.");

        var now = DateTimeOffset.UtcNow;
        var results = new List<ExternalPriceQuote>(Coins.Length);

        foreach (var (coinGeckoId, symbol) in Coins)
        {
            if (!payload.TryGetValue(coinGeckoId, out var price) || price.Usd <= 0)
            {
                continue;
            }

            results.Add(CreateQuote(symbol, price, now));
        }

        if (results.Count == 0)
        {
            throw new InvalidOperationException("CoinGecko returned no usable crypto quotes.");
        }

        return results;
    }

    private ExternalPriceQuote CreateQuote(string symbol, CoinGeckoPrice price, DateTimeOffset quotedAt)
    {
        decimal? changePercent = price.Usd24hChange;
        decimal? change = changePercent is null
            ? null
            : price.Usd * (changePercent.Value / 100m);

        return new ExternalPriceQuote(symbol, price.Usd, quotedAt, Name, change, changePercent);
    }

    private sealed class CoinGeckoPrice
    {
        [JsonPropertyName("usd")]
        public decimal Usd { get; init; }

        [JsonPropertyName("usd_24h_change")]
        public decimal? Usd24hChange { get; init; }
    }
}
