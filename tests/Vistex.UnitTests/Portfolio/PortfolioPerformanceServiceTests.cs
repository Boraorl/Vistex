using Microsoft.Extensions.Logging.Abstractions;
using Vistex.Application.Market.Dtos;
using Vistex.Application.Market.Interfaces;
using Vistex.Application.Market.Models;
using Vistex.Application.Portfolio.Interfaces;
using Vistex.Application.Portfolio.Services;
using Vistex.Domain.Market;
using Vistex.Domain.Portfolio;

namespace Vistex.UnitTests.Portfolio;

public class PortfolioPerformanceServiceTests
{
    private static Asset MakeAsset(string symbol, Vistex.Domain.Enums.AssetType type, string quoteCurrency)
        => Asset.Create(symbol, symbol, type, symbol, quoteCurrency);

    [Fact]
    public async Task GetPerformanceAsync_ReturnsEmptyCoverage_WhenNoTransactions()
    {
        var service = new PortfolioPerformanceService(
            new FakeTransactionStore(),
            new FakeHistoryStore([]),
            new FakeQuoteService([]),
            NullLogger<PortfolioPerformanceService>.Instance);

        var result = await service.GetPerformanceAsync("1d");

        Assert.Equal("Empty", result.Coverage);
        Assert.Empty(result.Points);
    }

    [Fact]
    public async Task GetPerformanceAsync_FallsBackToTransactionPrice_WhenNoLocalHistoryExists()
    {
        var now = DateTimeOffset.UtcNow;
        var apple = MakeAsset("AAPL", Vistex.Domain.Enums.AssetType.Equity, "USD");

        var store = new FakeTransactionStore();
        store.Add(PortfolioTransaction.Create(apple.Id, TransactionSide.Buy, 2, 150, 0, now.AddDays(-10)), apple);

        var service = new PortfolioPerformanceService(
            store,
            new FakeHistoryStore([]), // no local history recorded for AAPL at all
            new FakeQuoteService([]),
            NullLogger<PortfolioPerformanceService>.Instance);

        var result = await service.GetPerformanceAsync("1d", "USD");

        Assert.Equal("Partial", result.Coverage); // no history anywhere -> ledger-price fallback used
        Assert.NotEmpty(result.Points);
        Assert.All(result.Points, p => Assert.Equal(300m, p.TotalValueBase)); // 2 * 150, flat since only tx price is known
    }

    [Fact]
    public async Task GetPerformanceAsync_PrefersLocalHistory_OverTransactionPrice()
    {
        var now = DateTimeOffset.UtcNow;
        var btc = MakeAsset("BTCUSD", Vistex.Domain.Enums.AssetType.Crypto, "USD");

        var store = new FakeTransactionStore();
        store.Add(PortfolioTransaction.Create(btc.Id, TransactionSide.Buy, 1, 10000, 0, now.AddDays(-10)), btc);

        // History covers the whole requested window (and the lookback buffer before it)
        // with a constant, known close price — distinct from the entered tx price so the
        // test fails if the service picks the wrong source.
        var history = new List<(string Symbol, PriceHistoryPointDto Point)>();
        for (var t = now.AddDays(-3); t <= now; t = t.AddHours(1))
        {
            history.Add(("BTCUSD", new PriceHistoryPointDto(t, 20000m)));
        }

        var service = new PortfolioPerformanceService(
            store,
            new FakeHistoryStore(history),
            new FakeQuoteService([]),
            NullLogger<PortfolioPerformanceService>.Instance);

        var result = await service.GetPerformanceAsync("1d", "USD");

        Assert.Equal("Full", result.Coverage);
        Assert.NotEmpty(result.Points);
        Assert.All(result.Points, p => Assert.Equal(20000m, p.TotalValueBase)); // 1 * 20000 close price
    }

    [Fact]
    public async Task GetPerformanceAsync_BumpsWindowToFirstTransaction_AndFlagsPartial_WhenPortfolioIsYounger()
    {
        var now = DateTimeOffset.UtcNow;
        var apple = MakeAsset("AAPL", Vistex.Domain.Enums.AssetType.Equity, "USD");
        var firstTx = now.AddDays(-5);

        var store = new FakeTransactionStore();
        store.Add(PortfolioTransaction.Create(apple.Id, TransactionSide.Buy, 1, 100, 0, firstTx), apple);

        var history = new List<(string Symbol, PriceHistoryPointDto Point)>();
        for (var t = firstTx; t <= now; t = t.AddDays(1))
        {
            history.Add(("AAPL", new PriceHistoryPointDto(t, 100m)));
        }

        var service = new PortfolioPerformanceService(
            store,
            new FakeHistoryStore(history),
            new FakeQuoteService([]),
            NullLogger<PortfolioPerformanceService>.Instance);

        // "30d" requested, but the portfolio has only existed for 5 days.
        var result = await service.GetPerformanceAsync("30d", "USD");

        Assert.Equal("Partial", result.Coverage);
        Assert.NotEmpty(result.Points);
        Assert.True(result.Points[0].TimestampUtc >= firstTx.AddMinutes(-1));
    }

    [Fact]
    public async Task GetPerformanceAsync_ConvertsUsingHistoricalUsdTryCross()
    {
        var now = DateTimeOffset.UtcNow;
        var apple = MakeAsset("AAPL", Vistex.Domain.Enums.AssetType.Equity, "USD");

        var store = new FakeTransactionStore();
        store.Add(PortfolioTransaction.Create(apple.Id, TransactionSide.Buy, 1, 100, 0, now.AddDays(-10)), apple);

        var history = new List<(string Symbol, PriceHistoryPointDto Point)>();
        for (var t = now.AddDays(-3); t <= now; t = t.AddHours(1))
        {
            history.Add(("AAPL", new PriceHistoryPointDto(t, 100m)));
            history.Add(("USDTRY", new PriceHistoryPointDto(t, 40m)));
        }

        var service = new PortfolioPerformanceService(
            store,
            new FakeHistoryStore(history),
            new FakeQuoteService([]),
            NullLogger<PortfolioPerformanceService>.Instance);

        var result = await service.GetPerformanceAsync("1d", "TRY");

        Assert.Equal("Full", result.Coverage);
        Assert.All(result.Points, p => Assert.Equal(4000m, p.TotalValueBase)); // 1 * 100 USD * 40 USDTRY
    }

    [Fact]
    public async Task GetPerformanceAsync_ThrowsForUnsupportedRange()
    {
        var apple = MakeAsset("AAPL", Vistex.Domain.Enums.AssetType.Equity, "USD");
        var store = new FakeTransactionStore();
        store.Add(PortfolioTransaction.Create(apple.Id, TransactionSide.Buy, 1, 100, 0, DateTimeOffset.UtcNow), apple);

        var service = new PortfolioPerformanceService(
            store,
            new FakeHistoryStore([]),
            new FakeQuoteService([]),
            NullLogger<PortfolioPerformanceService>.Instance);

        await Assert.ThrowsAsync<ArgumentException>(() => service.GetPerformanceAsync("5d"));
    }

    private sealed class FakeTransactionStore : IPortfolioTransactionStore
    {
        private readonly List<PortfolioTransaction> _transactions = [];

        public void Add(PortfolioTransaction transaction, Asset asset)
        {
            typeof(PortfolioTransaction)
                .GetProperty(nameof(PortfolioTransaction.Asset))!
                .SetValue(transaction, asset);
            _transactions.Add(transaction);
        }

        public Task<IReadOnlyList<PortfolioTransaction>> GetAllAsync(CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<PortfolioTransaction>>(_transactions);

        public Task AddAsync(PortfolioTransaction transaction, CancellationToken cancellationToken = default)
        {
            _transactions.Add(transaction);
            return Task.CompletedTask;
        }

        public Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken = default)
        {
            var removed = _transactions.RemoveAll(t => t.Id == id) > 0;
            return Task.FromResult(removed);
        }
    }

    private sealed class FakeHistoryStore(List<(string Symbol, PriceHistoryPointDto Point)> points) : IPriceHistoryStore
    {
        public Task<PriceHistoryWriteResult> RecordManyAsync(
            IReadOnlyList<PriceHistoryTick> ticks, CancellationToken cancellationToken = default)
            => Task.FromResult(new PriceHistoryWriteResult(0, 0));

        public Task<IReadOnlyList<PriceHistoryPointDto>> GetHistoryAsync(
            string symbol, DateTimeOffset fromUtc, DateTimeOffset toUtc, CancellationToken cancellationToken = default)
        {
            var upper = symbol.ToUpperInvariant();
            IReadOnlyList<PriceHistoryPointDto> result = points
                .Where(p => p.Symbol.ToUpperInvariant() == upper
                    && p.Point.BucketStartUtc >= fromUtc
                    && p.Point.BucketStartUtc <= toUtc)
                .Select(p => p.Point)
                .OrderBy(p => p.BucketStartUtc)
                .ToList();
            return Task.FromResult(result);
        }

        public Task<int> DeleteOlderThanAsync(DateTimeOffset cutoffUtc, CancellationToken cancellationToken = default)
            => Task.FromResult(0);
    }

    private sealed class FakeQuoteService(IReadOnlyList<QuoteDto> quotes) : IQuoteService
    {
        public Task<IReadOnlyList<QuoteDto>> GetLatestQuotesAsync(CancellationToken cancellationToken = default)
            => Task.FromResult(quotes);
    }
}
