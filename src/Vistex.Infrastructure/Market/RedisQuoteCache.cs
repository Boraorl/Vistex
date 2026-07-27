using System.Text.Json;
using StackExchange.Redis;
using Vistex.Application.Market.Dtos;
using Vistex.Application.Market.Interfaces;

namespace Vistex.Infrastructure.Market;

public sealed class RedisQuoteCache(IConnectionMultiplexer multiplexer) : IQuoteCache
{
    private const string CacheKey = "vistex:market:quotes:latest";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    public async Task<IReadOnlyList<QuoteDto>?> GetAsync(CancellationToken cancellationToken = default)
    {
        var db = multiplexer.GetDatabase();
        var value = await db.StringGetAsync(CacheKey);
        if (value.IsNullOrEmpty)
        {
            return null;
        }

        return JsonSerializer.Deserialize<List<QuoteDto>>(value!, JsonOptions);
    }

    public async Task SetAsync(
        IReadOnlyList<QuoteDto> quotes,
        TimeSpan timeToLive,
        CancellationToken cancellationToken = default)
    {
        var db = multiplexer.GetDatabase();
        var payload = JsonSerializer.Serialize(quotes, JsonOptions);
        await db.StringSetAsync(CacheKey, payload, timeToLive);
    }
}
