using System.Net.Http.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Vistex.Application.Market.Catalog;
using Vistex.Application.Market.Dtos;
using Vistex.Application.Market.Interfaces;
using Vistex.Domain.Enums;
using Vistex.Infrastructure.Options;

namespace Vistex.Infrastructure.Market.Providers;

/// <summary>
/// Company profile ("fundamentals lite") for equities via Finnhub's free
/// /stock/profile2 endpoint. Cached in-memory for a day — this metadata almost
/// never changes, and the free-tier rate limit is shared with live quote polling.
/// </summary>
public sealed class FinnhubProfileProvider(
    HttpClient httpClient,
    IOptions<FinnhubOptions> options,
    IMemoryCache cache,
    ILogger<FinnhubProfileProvider> logger) : IAssetProfileProvider
{
    private static readonly TimeSpan CacheTtl = TimeSpan.FromHours(24);

    public async Task<AssetProfileDto?> GetProfileAsync(
        string symbol,
        CancellationToken cancellationToken = default)
    {
        var upper = symbol.Trim().ToUpperInvariant();
        var asset = AssetCatalog.All.FirstOrDefault(a => a.Symbol == upper);
        if (asset is null || asset.Type != AssetType.Equity)
        {
            // Fundamentals are equity-only for now — other classes (FX/crypto/commodity)
            // don't have a "company" to profile.
            return null;
        }

        var cacheKey = $"asset-profile:{upper}";
        if (cache.TryGetValue<AssetProfileDto?>(cacheKey, out var cached))
        {
            return cached;
        }

        if (string.IsNullOrWhiteSpace(options.Value.ApiKey))
        {
            return null;
        }

        try
        {
            var finnhubSymbol = FinnhubSymbolMapper.ToFinnhub(upper);
            var path =
                $"api/v1/stock/profile2?symbol={Uri.EscapeDataString(finnhubSymbol)}&token={Uri.EscapeDataString(options.Value.ApiKey)}";
            var payload = await httpClient.GetFromJsonAsync<FinnhubProfileResponse>(path, cancellationToken);

            var dto = string.IsNullOrWhiteSpace(payload?.Name)
                ? null
                : new AssetProfileDto(
                    upper,
                    payload.Name,
                    NullIfBlank(payload.FinnhubIndustry),
                    NullIfBlank(payload.Exchange),
                    NullIfBlank(payload.Country),
                    NullIfBlank(payload.WebUrl),
                    NullIfBlank(payload.Logo),
                    // Finnhub reports this in millions of USD.
                    payload.MarketCapitalization is > 0 ? payload.MarketCapitalization * 1_000_000 : null,
                    NullIfBlank(payload.Ipo),
                    NullIfBlank(payload.Currency));

            cache.Set(cacheKey, dto, CacheTtl);
            return dto;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Finnhub profile lookup failed for {Symbol}", upper);
            return null;
        }
    }

    private static string? NullIfBlank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value;

    private sealed class FinnhubProfileResponse
    {
        [JsonPropertyName("name")]
        public string? Name { get; init; }

        [JsonPropertyName("finnhubIndustry")]
        public string? FinnhubIndustry { get; init; }

        [JsonPropertyName("exchange")]
        public string? Exchange { get; init; }

        [JsonPropertyName("country")]
        public string? Country { get; init; }

        [JsonPropertyName("weburl")]
        public string? WebUrl { get; init; }

        [JsonPropertyName("logo")]
        public string? Logo { get; init; }

        [JsonPropertyName("marketCapitalization")]
        public decimal? MarketCapitalization { get; init; }

        [JsonPropertyName("ipo")]
        public string? Ipo { get; init; }

        [JsonPropertyName("currency")]
        public string? Currency { get; init; }
    }
}
