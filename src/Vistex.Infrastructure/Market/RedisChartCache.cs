using System.Text.Json;
using StackExchange.Redis;
using Vistex.Application.Market.Dtos;
using Vistex.Application.Market.Interfaces;

namespace Vistex.Infrastructure.Market;

/// <summary>Cache-aside layer for composed charts — avoids re-hitting local history/provider on every view.</summary>
public sealed class RedisChartCache(IConnectionMultiplexer multiplexer) : IChartCache
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    public async Task<ChartResultDto?> GetAsync(
        string symbol,
        int days,
        CancellationToken cancellationToken = default)
    {
        var db = multiplexer.GetDatabase();
        var value = await db.StringGetAsync(Key(symbol, days));
        if (value.IsNullOrEmpty)
        {
            return null;
        }

        return JsonSerializer.Deserialize<ChartResultDto>(value!, JsonOptions);
    }

    public async Task SetAsync(
        string symbol,
        int days,
        ChartResultDto chart,
        TimeSpan timeToLive,
        CancellationToken cancellationToken = default)
    {
        var db = multiplexer.GetDatabase();
        var payload = JsonSerializer.Serialize(chart, JsonOptions);
        await db.StringSetAsync(Key(symbol, days), payload, timeToLive);
    }

    private static string Key(string symbol, int days) => $"vistex:chart:{symbol.ToUpperInvariant()}:{days}";
}
