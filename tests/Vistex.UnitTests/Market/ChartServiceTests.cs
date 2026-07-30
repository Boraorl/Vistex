using Microsoft.Extensions.Logging.Abstractions;
using Vistex.Application.Market.Dtos;
using Vistex.Application.Market.Interfaces;
using Vistex.Application.Market.Models;
using Vistex.Application.Market.Services;

namespace Vistex.UnitTests.Market;

public class ChartServiceTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 10, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task GetChartAsync_ReturnsCachedChart_WithoutTouchingHistoryOrProvider()
    {
        var cachedChart = new ChartResultDto("BTCUSD", 7, [new ChartPointDto(1, 100m)]);
        var cache = new FakeChartCache { Cached = cachedChart };
        var history = new FakePriceHistoryStore { ThrowIfCalled = true };
        var crypto = new FakeCryptoChartProvider { ThrowIfCalled = true };
        var market = new FakeMarketHistoryChartProvider { ThrowIfCalled = true };

        var service = CreateService(cache, history, crypto, market);

        var result = await service.GetChartAsync("BTCUSD", 7);

        Assert.Same(cachedChart, result);
        Assert.Equal(0, cache.SetCallCount);
    }

    [Fact]
    public async Task GetChartAsync_UsesLocalHistory_WhenItCoversTheRequestedWindow()
    {
        var cache = new FakeChartCache();
        var history = new FakePriceHistoryStore
        {
            Points =
            [
                new PriceHistoryPointDto(Now.AddDays(-7), 100m),
                new PriceHistoryPointDto(Now.AddDays(-4), 102m),
                new PriceHistoryPointDto(Now, 105m),
            ],
        };
        var crypto = new FakeCryptoChartProvider { ThrowIfCalled = true };
        var market = new FakeMarketHistoryChartProvider { ThrowIfCalled = true };

        var service = CreateService(cache, history, crypto, market);

        var result = await service.GetChartAsync("BTCUSD", 7);

        Assert.NotNull(result);
        Assert.Equal(3, result!.Points.Count);
        Assert.Equal(1, cache.SetCallCount);
    }

    [Fact]
    public async Task GetChartAsync_FallsBackToCryptoProvider_WhenLocalHistoryIsTooSparse()
    {
        var cache = new FakeChartCache();
        var history = new FakePriceHistoryStore
        {
            Points =
            [
                new PriceHistoryPointDto(Now.AddMinutes(-2), 100m),
                new PriceHistoryPointDto(Now, 100.5m),
            ],
        };
        var providerChart = new ChartResultDto("BTCUSD", 7, [new ChartPointDto(1, 100m), new ChartPointDto(2, 110m)]);
        var crypto = new FakeCryptoChartProvider { Result = providerChart };
        var market = new FakeMarketHistoryChartProvider { ThrowIfCalled = true };

        var service = CreateService(cache, history, crypto, market);

        var result = await service.GetChartAsync("BTCUSD", 7);

        Assert.Same(providerChart, result);
        Assert.Equal(1, cache.SetCallCount);
    }

    [Fact]
    public async Task GetChartAsync_FallsBackToMarketHistory_WhenCryptoHasNoData()
    {
        var cache = new FakeChartCache();
        var history = new FakePriceHistoryStore { Points = [] };
        var marketChart = new ChartResultDto(
            "USDTRY",
            7,
            [
                new ChartPointDto(Now.AddDays(-6).ToUnixTimeMilliseconds(), 34m),
                new ChartPointDto(Now.ToUnixTimeMilliseconds(), 35m),
            ]);
        var crypto = new FakeCryptoChartProvider { Result = null };
        var market = new FakeMarketHistoryChartProvider { Result = marketChart };

        var service = CreateService(cache, history, crypto, market);

        var result = await service.GetChartAsync("USDTRY", 7);

        Assert.Same(marketChart, result);
        Assert.Equal(1, cache.SetCallCount);
        Assert.Equal(2, history.RecordedTicks.Count);
    }

    [Fact]
    public async Task GetChartAsync_UsesSparseLocalHistory_WhenNoProviderIsAvailable()
    {
        var cache = new FakeChartCache();
        var history = new FakePriceHistoryStore
        {
            Points =
            [
                new PriceHistoryPointDto(Now.AddMinutes(-2), 190m),
                new PriceHistoryPointDto(Now, 191m),
            ],
        };
        var crypto = new FakeCryptoChartProvider { Result = null };
        var market = new FakeMarketHistoryChartProvider { Result = null };

        var service = CreateService(cache, history, crypto, market);

        var result = await service.GetChartAsync("AAPL", 7);

        Assert.NotNull(result);
        Assert.Equal(2, result!.Points.Count);
        Assert.Equal(1, cache.SetCallCount);
    }

    [Fact]
    public async Task GetChartAsync_ReturnsNull_WhenNothingIsAvailableAnywhere()
    {
        var cache = new FakeChartCache();
        var history = new FakePriceHistoryStore { Points = [] };
        var crypto = new FakeCryptoChartProvider { Result = null };
        var market = new FakeMarketHistoryChartProvider { Result = null };

        var service = CreateService(cache, history, crypto, market);

        var result = await service.GetChartAsync("UNKNOWN", 30);

        Assert.Null(result);
        Assert.Equal(0, cache.SetCallCount);
    }

    private static ChartService CreateService(
        IChartCache cache,
        IPriceHistoryStore history,
        ICryptoChartProvider crypto,
        IMarketHistoryChartProvider market)
        => new(cache, history, crypto, market, NullLogger<ChartService>.Instance);

    private sealed class FakeChartCache : IChartCache
    {
        public ChartResultDto? Cached { get; set; }
        public int SetCallCount { get; private set; }

        public Task<ChartResultDto?> GetAsync(string symbol, int days, CancellationToken cancellationToken = default)
            => Task.FromResult(Cached);

        public Task SetAsync(
            string symbol,
            int days,
            ChartResultDto chart,
            TimeSpan timeToLive,
            CancellationToken cancellationToken = default)
        {
            SetCallCount++;
            return Task.CompletedTask;
        }
    }

    private sealed class FakePriceHistoryStore : IPriceHistoryStore
    {
        public IReadOnlyList<PriceHistoryPointDto> Points { get; set; } = [];
        public List<PriceHistoryTick> RecordedTicks { get; } = [];
        public bool ThrowIfCalled { get; set; }

        public Task<PriceHistoryWriteResult> RecordManyAsync(
            IReadOnlyList<PriceHistoryTick> ticks,
            CancellationToken cancellationToken = default)
        {
            RecordedTicks.AddRange(ticks);
            return Task.FromResult(new PriceHistoryWriteResult(ticks.Count, 0));
        }

        public Task<IReadOnlyList<PriceHistoryPointDto>> GetHistoryAsync(
            string symbol,
            DateTimeOffset fromUtc,
            DateTimeOffset toUtc,
            CancellationToken cancellationToken = default)
        {
            if (ThrowIfCalled)
            {
                throw new InvalidOperationException("Expected the Redis cache hit to short-circuit history lookup.");
            }

            return Task.FromResult(Points);
        }

        public Task<int> DeleteOlderThanAsync(DateTimeOffset cutoffUtc, CancellationToken cancellationToken = default)
            => throw new NotSupportedException("Not used by ChartService.");
    }

    private sealed class FakeCryptoChartProvider : ICryptoChartProvider
    {
        public ChartResultDto? Result { get; set; }
        public bool ThrowIfCalled { get; set; }

        public Task<ChartResultDto?> GetChartAsync(
            string symbol,
            int days,
            CancellationToken cancellationToken = default)
        {
            if (ThrowIfCalled)
            {
                throw new InvalidOperationException("Expected an earlier hit to short-circuit the provider call.");
            }

            return Task.FromResult(Result);
        }
    }

    private sealed class FakeMarketHistoryChartProvider : IMarketHistoryChartProvider
    {
        public ChartResultDto? Result { get; set; }
        public bool ThrowIfCalled { get; set; }

        public Task<ChartResultDto?> GetChartAsync(
            string symbol,
            int days,
            CancellationToken cancellationToken = default)
        {
            if (ThrowIfCalled)
            {
                throw new InvalidOperationException("Expected an earlier hit to short-circuit the market history call.");
            }

            return Task.FromResult(Result);
        }
    }
}
