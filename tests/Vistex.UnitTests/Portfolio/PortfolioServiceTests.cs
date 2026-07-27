using Vistex.Application.Market.Dtos;
using Vistex.Application.Market.Interfaces;
using Vistex.Application.Portfolio.Interfaces;
using Vistex.Application.Portfolio.Services;
using Vistex.Domain.Market;
using Vistex.Domain.Portfolio;

namespace Vistex.UnitTests.Portfolio;

public class PortfolioServiceTests
{
    private static Asset MakeAsset(string symbol, string name, Vistex.Domain.Enums.AssetType type, string quoteCurrency)
        => Asset.Create(symbol, name, type, symbol, quoteCurrency);

    [Fact]
    public async Task GetSummaryAsync_ComputesAverageCostAndRealizedPnl_AcrossBuyBuySell()
    {
        var apple = MakeAsset("AAPL", "Apple", Vistex.Domain.Enums.AssetType.Equity, "USD");
        var store = new FakeTransactionStore();
        store.Add(PortfolioTransaction.Create(apple.Id, TransactionSide.Buy, 1, 100, 0, DateTimeOffset.Parse("2026-01-01Z")), apple);
        store.Add(PortfolioTransaction.Create(apple.Id, TransactionSide.Buy, 1, 200, 0, DateTimeOffset.Parse("2026-02-01Z")), apple);
        store.Add(PortfolioTransaction.Create(apple.Id, TransactionSide.Sell, 1, 250, 0, DateTimeOffset.Parse("2026-03-01Z")), apple);

        var quotes = new List<QuoteDto>
        {
            new("AAPL", "Apple", "Equity", 300m, "USD", null, -1m, "test", DateTimeOffset.UtcNow),
            new("USDTRY", "US Dollar / Turkish Lira", "Forex", 40m, "TRY", null, null, "test", DateTimeOffset.UtcNow),
        };

        var service = new PortfolioService(store, new FakeAssetSyncService([apple]), new FakeQuoteService(quotes));

        var summary = await service.GetSummaryAsync();

        Assert.Equal(1, summary.HoldingsCount);
        var holding = Assert.Single(summary.Holdings);
        Assert.Equal(1m, holding.Quantity);
        Assert.Equal(150m, holding.AverageCost); // remaining lot cost basis after selling the cheaper unit-average lot
        Assert.Equal(100m, holding.RealizedPnl); // sold at 250 vs 150 average cost
        Assert.Equal(150m, holding.UnrealizedPnl); // 300 current price - 150 cost basis
        Assert.Equal(4000m, summary.TotalRealizedPnl); // 100 USD * 40 USDTRY
        Assert.Equal(6000m, summary.TotalUnrealizedPnl); // 150 USD * 40 USDTRY
        Assert.Equal(12000m, summary.TotalMarketValue); // 1 * 300 * 40
    }

    [Fact]
    public async Task GetSummaryAsync_ConvertsTryQuotedHoldings_WithoutFxRate()
    {
        var thyao = MakeAsset("THYAO", "Turkish Airlines", Vistex.Domain.Enums.AssetType.Bist, "TRY");
        var store = new FakeTransactionStore();
        store.Add(PortfolioTransaction.Create(thyao.Id, TransactionSide.Buy, 10, 300, 10, DateTimeOffset.Parse("2026-01-01Z")), thyao);

        var quotes = new List<QuoteDto>
        {
            new("THYAO", "Turkish Airlines", "Bist", 320m, "TRY", null, 2.5m, "test", DateTimeOffset.UtcNow),
        };

        var service = new PortfolioService(store, new FakeAssetSyncService([thyao]), new FakeQuoteService(quotes));

        var summary = await service.GetSummaryAsync();

        var holding = Assert.Single(summary.Holdings);
        Assert.Equal(1m, holding.FxRateToBase);
        Assert.Equal(3010m, holding.CostBasis); // 10*300 + 10 fee
        Assert.Equal(3200m, holding.MarketValueBase); // same as native since already TRY
    }

    [Fact]
    public async Task GetSummaryAsync_ExcludesFullyClosedPositions_ButKeepsRealizedPnl()
    {
        var btc = MakeAsset("BTCUSD", "Bitcoin", Vistex.Domain.Enums.AssetType.Crypto, "USD");
        var store = new FakeTransactionStore();
        store.Add(PortfolioTransaction.Create(btc.Id, TransactionSide.Buy, 1, 10000, 0, DateTimeOffset.Parse("2026-01-01Z")), btc);
        store.Add(PortfolioTransaction.Create(btc.Id, TransactionSide.Sell, 1, 15000, 0, DateTimeOffset.Parse("2026-02-01Z")), btc);

        var quotes = new List<QuoteDto>
        {
            new("USDTRY", "US Dollar / Turkish Lira", "Forex", 40m, "TRY", null, null, "test", DateTimeOffset.UtcNow),
        };

        var service = new PortfolioService(store, new FakeAssetSyncService([btc]), new FakeQuoteService(quotes));

        var summary = await service.GetSummaryAsync();

        Assert.Empty(summary.Holdings);
        Assert.Equal(0, summary.HoldingsCount);
        Assert.Equal(200000m, summary.TotalRealizedPnl); // 5000 USD profit * 40 USDTRY
    }

    [Fact]
    public async Task GetSummaryAsync_ConvertsToUsdBase_UsingUsdTryCross()
    {
        var thyao = MakeAsset("THYAO", "Turkish Airlines", Vistex.Domain.Enums.AssetType.Bist, "TRY");
        var apple = MakeAsset("AAPL", "Apple", Vistex.Domain.Enums.AssetType.Equity, "USD");
        var store = new FakeTransactionStore();
        store.Add(PortfolioTransaction.Create(thyao.Id, TransactionSide.Buy, 100, 300, 0, DateTimeOffset.Parse("2026-01-01Z")), thyao);
        store.Add(PortfolioTransaction.Create(apple.Id, TransactionSide.Buy, 1, 150, 0, DateTimeOffset.Parse("2026-01-01Z")), apple);

        var quotes = new List<QuoteDto>
        {
            new("THYAO", "Turkish Airlines", "Bist", 300m, "TRY", null, null, "test", DateTimeOffset.UtcNow),
            new("AAPL", "Apple", "Equity", 150m, "USD", null, null, "test", DateTimeOffset.UtcNow),
            new("USDTRY", "US Dollar / Turkish Lira", "Forex", 40m, "TRY", null, null, "test", DateTimeOffset.UtcNow),
        };

        var service = new PortfolioService(store, new FakeAssetSyncService([thyao, apple]), new FakeQuoteService(quotes));

        var summary = await service.GetSummaryAsync("USD");

        Assert.Equal("USD", summary.BaseCurrency);

        var thyaoHolding = summary.Holdings.Single(h => h.Symbol == "THYAO");
        Assert.Equal(1m / 40m, thyaoHolding.FxRateToBase); // TRY -> USD via 1/USDTRY
        Assert.Equal(30000m / 40m, thyaoHolding.MarketValueBase); // 100*300 TRY converted to USD

        var appleHolding = summary.Holdings.Single(h => h.Symbol == "AAPL");
        Assert.Equal(1m, appleHolding.FxRateToBase); // already USD
        Assert.Equal(150m, appleHolding.MarketValueBase);

        Assert.Equal(30000m / 40m + 150m, summary.TotalMarketValue);
    }

    [Fact]
    public async Task GetSummaryAsync_ConvertsToEurBase_CrossingUsdViaTry()
    {
        var apple = MakeAsset("AAPL", "Apple", Vistex.Domain.Enums.AssetType.Equity, "USD");
        var store = new FakeTransactionStore();
        store.Add(PortfolioTransaction.Create(apple.Id, TransactionSide.Buy, 2, 100, 0, DateTimeOffset.Parse("2026-01-01Z")), apple);

        var quotes = new List<QuoteDto>
        {
            new("AAPL", "Apple", "Equity", 100m, "USD", null, null, "test", DateTimeOffset.UtcNow),
            new("USDTRY", "US Dollar / Turkish Lira", "Forex", 40m, "TRY", null, null, "test", DateTimeOffset.UtcNow),
            new("EURTRY", "Euro / Turkish Lira", "Forex", 44m, "TRY", null, null, "test", DateTimeOffset.UtcNow),
        };

        var service = new PortfolioService(store, new FakeAssetSyncService([apple]), new FakeQuoteService(quotes));

        var summary = await service.GetSummaryAsync("EUR");

        Assert.Equal("EUR", summary.BaseCurrency);
        var holding = Assert.Single(summary.Holdings);
        // USD -> EUR cross via TRY: usdTryRate / eurTryRate = 40/44
        Assert.Equal(40m / 44m, holding.FxRateToBase);
        Assert.Equal(200m * (40m / 44m), holding.MarketValueBase);
    }

    [Fact]
    public async Task GetSummaryAsync_TryQuotedHolding_ToEurBase_UsesInverseEurTryCross()
    {
        var thyao = MakeAsset("THYAO", "Turkish Airlines", Vistex.Domain.Enums.AssetType.Bist, "TRY");
        var store = new FakeTransactionStore();
        store.Add(PortfolioTransaction.Create(thyao.Id, TransactionSide.Buy, 10, 44, 0, DateTimeOffset.Parse("2026-01-01Z")), thyao);

        var quotes = new List<QuoteDto>
        {
            new("THYAO", "Turkish Airlines", "Bist", 44m, "TRY", null, null, "test", DateTimeOffset.UtcNow),
            new("EURTRY", "Euro / Turkish Lira", "Forex", 44m, "TRY", null, null, "test", DateTimeOffset.UtcNow),
        };

        var service = new PortfolioService(store, new FakeAssetSyncService([thyao]), new FakeQuoteService(quotes));

        var summary = await service.GetSummaryAsync("EUR");

        var holding = Assert.Single(summary.Holdings);
        Assert.Equal(1m / 44m, holding.FxRateToBase);
        // 440 TRY / 44 EURTRY = 10 EUR, modulo the last few digits of decimal's own
        // division precision (~28-29 significant digits) — irrelevant at the 8-decimal
        // precision actually persisted/displayed, but asserted exactly against the same
        // arithmetic the service performs so this test isn't itself a false negative.
        Assert.Equal(440m * (1m / 44m), holding.MarketValueBase);
        Assert.Equal(10m, Math.Round(holding.MarketValueBase, 8));
    }

    [Fact]
    public async Task GetSummaryAsync_DefaultsToTry_WhenBaseCurrencyNotSupplied()
    {
        var apple = MakeAsset("AAPL", "Apple", Vistex.Domain.Enums.AssetType.Equity, "USD");
        var store = new FakeTransactionStore();
        store.Add(PortfolioTransaction.Create(apple.Id, TransactionSide.Buy, 1, 100, 0, DateTimeOffset.Parse("2026-01-01Z")), apple);

        var quotes = new List<QuoteDto>
        {
            new("AAPL", "Apple", "Equity", 100m, "USD", null, null, "test", DateTimeOffset.UtcNow),
            new("USDTRY", "US Dollar / Turkish Lira", "Forex", 40m, "TRY", null, null, "test", DateTimeOffset.UtcNow),
        };

        var service = new PortfolioService(store, new FakeAssetSyncService([apple]), new FakeQuoteService(quotes));

        var summary = await service.GetSummaryAsync();

        Assert.Equal("TRY", summary.BaseCurrency);
    }

    [Fact]
    public async Task GetSummaryAsync_PreservesFullDecimalPrecision_NoRoundingDriftBetweenBuyAndAverageCost()
    {
        // Regression guard for the "I entered 150 but the app showed 149" investigation:
        // confirms the average-cost math itself introduces no rounding drift — a single
        // Buy's AverageCost must come back as exactly the entered PricePerUnit, and a
        // second Buy at a different price must average out to an exact decimal value
        // with no truncation, down to 8 decimal places (matching the EF Core precision
        // configured for PricePerUnit/Quantity in PortfolioTransactionConfiguration).
        var apple = MakeAsset("AAPL", "Apple", Vistex.Domain.Enums.AssetType.Equity, "USD");
        var store = new FakeTransactionStore();
        store.Add(PortfolioTransaction.Create(apple.Id, TransactionSide.Buy, 10m, 150m, 0m, DateTimeOffset.Parse("2026-01-01Z")), apple);

        var quotes = new List<QuoteDto>
        {
            new("AAPL", "Apple", "Equity", 150m, "USD", null, null, "test", DateTimeOffset.UtcNow),
            new("USDTRY", "US Dollar / Turkish Lira", "Forex", 40m, "TRY", null, null, "test", DateTimeOffset.UtcNow),
        };

        var service = new PortfolioService(store, new FakeAssetSyncService([apple]), new FakeQuoteService(quotes));
        var summary = await service.GetSummaryAsync();

        var holding = Assert.Single(summary.Holdings);
        Assert.Equal(150m, holding.AverageCost); // exact, no drift toward 149.xx
        Assert.Equal(1500m, holding.CostBasis);

        // A second buy at a fractional price (1/3 quantity weighting) must still average
        // out exactly — decimal division here is exact to the precision configured, and
        // is never truncated/floored before being returned to the API.
        store.Add(PortfolioTransaction.Create(apple.Id, TransactionSide.Buy, 5m, 90m, 0m, DateTimeOffset.Parse("2026-01-02Z")), apple);
        var summary2 = await service.GetSummaryAsync();
        var holding2 = Assert.Single(summary2.Holdings);
        // (10*150 + 5*90) / 15 = 2400 / 15 = 130 exactly
        Assert.Equal(130m, holding2.AverageCost);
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

    private sealed class FakeAssetSyncService(IReadOnlyList<Asset> assets) : IAssetSyncService
    {
        public Task<IReadOnlyDictionary<string, Asset>> EnsureCatalogAssetsAsync(CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyDictionary<string, Asset>>(
                assets.ToDictionary(a => a.Symbol));
    }

    private sealed class FakeQuoteService(IReadOnlyList<QuoteDto> quotes) : IQuoteService
    {
        public Task<IReadOnlyList<QuoteDto>> GetLatestQuotesAsync(CancellationToken cancellationToken = default)
            => Task.FromResult(quotes);
    }
}
