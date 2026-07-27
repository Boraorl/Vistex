using Microsoft.EntityFrameworkCore;
using Vistex.Application.Market.Models;
using Vistex.Infrastructure.Market;
using Vistex.Infrastructure.Persistence;

namespace Vistex.UnitTests.Market;

/// <summary>
/// Exercises <see cref="PriceHistoryStore"/> against a real <see cref="VistexDbContext"/>
/// (EF InMemory provider) so the upsert-per-minute and retention semantics are verified
/// through actual EF Core query/SaveChanges behavior, not hand-rolled fakes.
/// </summary>
public sealed class PriceHistoryStoreTests : IDisposable
{
    private readonly VistexDbContext _dbContext;
    private readonly PriceHistoryStore _store;

    public PriceHistoryStoreTests()
    {
        var options = new DbContextOptionsBuilder<VistexDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

        _dbContext = new VistexDbContext(options);
        _store = new PriceHistoryStore(_dbContext);
    }

    public void Dispose()
    {
        _dbContext.Dispose();
    }

    [Fact]
    public async Task RecordManyAsync_TwoTicksSameMinute_UpsertsSingleBucket_KeepingLatestPrice()
    {
        var minute = new DateTimeOffset(2026, 1, 1, 10, 30, 0, TimeSpan.Zero);

        var result = await _store.RecordManyAsync(
        [
            new PriceHistoryTick("btcusd", 65000m, minute.AddSeconds(5)),
            new PriceHistoryTick("btcusd", 65100m, minute.AddSeconds(40)),
        ]);

        Assert.Equal(1, result.BucketsCreated);
        Assert.Equal(0, result.BucketsUpdated);

        var points = await _store.GetHistoryAsync("BTCUSD", minute.AddMinutes(-1), minute.AddMinutes(1));
        var point = Assert.Single(points);
        Assert.Equal(65100m, point.ClosePrice);
    }

    [Fact]
    public async Task RecordManyAsync_SecondCallSameMinute_UpdatesExistingBucket()
    {
        var minute = new DateTimeOffset(2026, 1, 1, 10, 30, 0, TimeSpan.Zero);

        var first = await _store.RecordManyAsync([new PriceHistoryTick("AAPL", 190m, minute.AddSeconds(2))]);
        var second = await _store.RecordManyAsync([new PriceHistoryTick("AAPL", 191.5m, minute.AddSeconds(50))]);

        Assert.Equal(1, first.BucketsCreated);
        Assert.Equal(0, first.BucketsUpdated);
        Assert.Equal(0, second.BucketsCreated);
        Assert.Equal(1, second.BucketsUpdated);

        var points = await _store.GetHistoryAsync("AAPL", minute.AddMinutes(-1), minute.AddMinutes(1));
        var point = Assert.Single(points);
        Assert.Equal(191.5m, point.ClosePrice);
    }

    [Fact]
    public async Task RecordManyAsync_DifferentMinutes_CreatesSeparateBuckets()
    {
        var baseMinute = new DateTimeOffset(2026, 1, 1, 10, 30, 0, TimeSpan.Zero);

        await _store.RecordManyAsync(
        [
            new PriceHistoryTick("ETHUSD", 3000m, baseMinute),
            new PriceHistoryTick("ETHUSD", 3010m, baseMinute.AddMinutes(1)),
            new PriceHistoryTick("ETHUSD", 3020m, baseMinute.AddMinutes(2)),
        ]);

        var points = await _store.GetHistoryAsync("ETHUSD", baseMinute.AddMinutes(-1), baseMinute.AddMinutes(5));

        Assert.Equal(3, points.Count);
        Assert.Equal([3000m, 3010m, 3020m], points.Select(p => p.ClosePrice));
    }

    [Fact]
    public async Task GetHistoryAsync_ExcludesPointsOutsideRequestedWindow()
    {
        var baseMinute = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

        await _store.RecordManyAsync(
        [
            new PriceHistoryTick("USDTRY", 34.0m, baseMinute),
            new PriceHistoryTick("USDTRY", 34.1m, baseMinute.AddDays(2)),
            new PriceHistoryTick("USDTRY", 34.2m, baseMinute.AddDays(10)),
        ]);

        var points = await _store.GetHistoryAsync("USDTRY", baseMinute.AddDays(1), baseMinute.AddDays(3));

        var point = Assert.Single(points);
        Assert.Equal(34.1m, point.ClosePrice);
    }

    [Fact]
    public async Task DeleteOlderThanAsync_RemovesOnlyBucketsPastRetention()
    {
        var now = DateTimeOffset.UtcNow;

        await _store.RecordManyAsync(
        [
            new PriceHistoryTick("BTCUSD", 60000m, now.AddDays(-120)), // stale — should be purged
            new PriceHistoryTick("BTCUSD", 65000m, now.AddDays(-1)),   // fresh — should survive
        ]);

        var deleted = await _store.DeleteOlderThanAsync(now.AddDays(-90));

        Assert.Equal(1, deleted);

        var remaining = await _store.GetHistoryAsync("BTCUSD", now.AddDays(-365), now);
        var point = Assert.Single(remaining);
        Assert.Equal(65000m, point.ClosePrice);
    }
}
