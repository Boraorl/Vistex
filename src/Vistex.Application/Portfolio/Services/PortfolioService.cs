using Vistex.Application.Market.Interfaces;
using Vistex.Application.Portfolio.Dtos;
using Vistex.Application.Portfolio.Interfaces;
using Vistex.Domain.Portfolio;

namespace Vistex.Application.Portfolio.Services;

/// <summary>
/// Aggregates the transaction ledger into holdings using the average-cost method —
/// the same default most brokerages use for non-tax-lot reporting (Investopedia).
/// Everything is priced in its native quote currency; totals are converted to the
/// caller's chosen reporting/base currency (TRY, USD or EUR) using the live USDTRY
/// and EURTRY crosses so BIST/TRY-forex and USD-quoted (equity/crypto/commodity)
/// holdings can be summed into one portfolio value regardless of which currency the
/// user wants to view totals in.
/// </summary>
public sealed class PortfolioService(
    IPortfolioTransactionStore store,
    IAssetSyncService assetSyncService,
    IQuoteService quoteService) : IPortfolioService
{
    private const string DefaultBaseCurrency = "TRY";
    private const decimal QuantityEpsilon = 0.00000001m;

    public static readonly IReadOnlyCollection<string> SupportedBaseCurrencies = ["TRY", "USD", "EUR"];

    public async Task<IReadOnlyList<PortfolioTransactionDto>> GetTransactionsAsync(
        CancellationToken cancellationToken = default)
    {
        var transactions = await store.GetAllAsync(cancellationToken);
        return transactions
            .OrderByDescending(t => t.ExecutedAt)
            .Select(ToDto)
            .ToList();
    }

    public async Task<PortfolioTransactionDto> AddTransactionAsync(
        AddTransactionRequest request,
        CancellationToken cancellationToken = default)
    {
        if (!Enum.TryParse<TransactionSide>(request.Side, ignoreCase: true, out var side))
        {
            throw new ArgumentException($"Invalid side '{request.Side}'. Expected Buy or Sell.", nameof(request));
        }

        var assetsBySymbol = await assetSyncService.EnsureCatalogAssetsAsync(cancellationToken);
        var symbol = request.Symbol.Trim().ToUpperInvariant();
        if (!assetsBySymbol.TryGetValue(symbol, out var asset))
        {
            throw new ArgumentException($"Unknown symbol '{symbol}'.", nameof(request));
        }

        var transaction = PortfolioTransaction.Create(
            asset.Id,
            side,
            request.Quantity,
            request.PricePerUnit,
            request.FeeAmount,
            request.ExecutedAt,
            request.Note);

        await store.AddAsync(transaction, cancellationToken);

        return new PortfolioTransactionDto(
            transaction.Id,
            asset.Symbol,
            asset.Name,
            asset.Type.ToString(),
            transaction.Side.ToString(),
            transaction.Quantity,
            transaction.PricePerUnit,
            transaction.FeeAmount,
            asset.QuoteCurrency,
            transaction.ExecutedAt,
            transaction.Note);
    }

    public Task<bool> DeleteTransactionAsync(Guid id, CancellationToken cancellationToken = default)
        => store.DeleteAsync(id, cancellationToken);

    public async Task<PortfolioSummaryDto> GetSummaryAsync(
        string? baseCurrency = null,
        CancellationToken cancellationToken = default)
    {
        var resolvedBaseCurrency = string.IsNullOrWhiteSpace(baseCurrency)
            ? DefaultBaseCurrency
            : baseCurrency.Trim().ToUpperInvariant();

        var transactions = await store.GetAllAsync(cancellationToken);
        var quotes = await quoteService.GetLatestQuotesAsync(cancellationToken);
        var quotesBySymbol = quotes.ToDictionary(
            q => q.Symbol.ToUpperInvariant(),
            q => q,
            StringComparer.Ordinal);

        // Every catalog asset is quoted in either TRY or USD (see AssetCatalog), so these
        // two crosses are enough to convert any holding into any of the three supported
        // base currencies (TRY/USD/EUR) — see ResolveFxRateToBase for the pair logic.
        decimal? usdTryRate = quotesBySymbol.TryGetValue("USDTRY", out var usdTry) ? usdTry.Price : null;
        decimal? eurTryRate = quotesBySymbol.TryGetValue("EURTRY", out var eurTry) ? eurTry.Price : null;

        var holdings = new List<HoldingDto>();
        var totalRealizedPnlBase = 0m;

        foreach (var group in transactions.GroupBy(t => t.AssetId))
        {
            var ordered = group.OrderBy(t => t.ExecutedAt).ToList();
            var asset = ordered[0].Asset;

            var quantity = 0m;
            var costBasis = 0m;
            var realizedPnl = 0m;

            foreach (var tx in ordered)
            {
                if (tx.Side == TransactionSide.Buy)
                {
                    costBasis += tx.Quantity * tx.PricePerUnit + tx.FeeAmount;
                    quantity += tx.Quantity;
                    continue;
                }

                // Sell: clamp to what's actually held so a mis-entered oversell can't
                // push the position negative or corrupt the running cost basis.
                var sellQty = Math.Min(tx.Quantity, quantity);
                if (sellQty <= 0)
                {
                    continue;
                }

                var avgCost = quantity > 0 ? costBasis / quantity : 0m;
                var costOfSold = avgCost * sellQty;
                var proceeds = sellQty * tx.PricePerUnit - tx.FeeAmount;

                realizedPnl += proceeds - costOfSold;
                quantity -= sellQty;
                costBasis -= costOfSold;
            }

            var fxRate = FxCrossCalculator.ResolveRateToBase(
                asset.QuoteCurrency, resolvedBaseCurrency, usdTryRate, eurTryRate);
            totalRealizedPnlBase += realizedPnl * fxRate;

            if (quantity <= QuantityEpsilon)
            {
                // Fully closed position — contributes to realized P&L only, no open holding row.
                continue;
            }

            quotesBySymbol.TryGetValue(asset.Symbol, out var quote);
            var averageCost = costBasis / quantity;
            var isPriceStale = quote is null;
            var currentPrice = quote?.Price ?? averageCost;

            var marketValue = quantity * currentPrice;
            var unrealizedPnl = marketValue - costBasis;
            var unrealizedPnlPercent = costBasis > 0 ? unrealizedPnl / costBasis * 100 : (decimal?)null;

            var dayChangeValue = quote?.Change24h is { } change24h ? quantity * change24h : 0m;

            holdings.Add(new HoldingDto(
                asset.Symbol,
                asset.Name,
                asset.Type.ToString(),
                asset.QuoteCurrency,
                quantity,
                averageCost,
                costBasis,
                currentPrice,
                marketValue,
                unrealizedPnl,
                unrealizedPnlPercent,
                realizedPnl,
                quote?.ChangePercent24h,
                dayChangeValue,
                marketValue * fxRate,
                unrealizedPnl * fxRate,
                dayChangeValue * fxRate,
                isPriceStale,
                fxRate));
        }

        var totalMarketValue = holdings.Sum(h => h.MarketValueBase);
        var totalCostBasisBase = holdings.Sum(h => h.CostBasis * h.FxRateToBase);
        var totalUnrealizedPnl = holdings.Sum(h => h.UnrealizedPnlBase);
        var totalUnrealizedPnlPercent = totalCostBasisBase > 0
            ? totalUnrealizedPnl / totalCostBasisBase * 100
            : (decimal?)null;

        var totalDayChangeValue = holdings.Sum(h => h.DayChangeValueBase);
        var priorDayValue = totalMarketValue - totalDayChangeValue;
        var totalDayChangePercent = priorDayValue > 0
            ? totalDayChangeValue / priorDayValue * 100
            : (decimal?)null;

        var allocationByClass = BuildAllocation(holdings, h => h.AssetType, totalMarketValue);
        var allocationByAsset = BuildAllocation(holdings, h => h.Symbol, totalMarketValue);
        var allocationByCurrency = BuildAllocation(holdings, h => h.QuoteCurrency, totalMarketValue);

        return new PortfolioSummaryDto(
            resolvedBaseCurrency,
            totalMarketValue,
            totalCostBasisBase,
            totalUnrealizedPnl,
            totalUnrealizedPnlPercent,
            totalRealizedPnlBase,
            totalDayChangeValue,
            totalDayChangePercent,
            holdings.Count,
            allocationByClass,
            allocationByAsset,
            allocationByCurrency,
            holdings.OrderByDescending(h => h.MarketValueBase).ToList());
    }

    private static List<AllocationSliceDto> BuildAllocation(
        List<HoldingDto> holdings,
        Func<HoldingDto, string> keySelector,
        decimal totalMarketValue)
    {
        return holdings
            .GroupBy(keySelector)
            .Select(g =>
            {
                var sliceValue = g.Sum(h => h.MarketValueBase);
                return new AllocationSliceDto(
                    g.Key,
                    sliceValue,
                    totalMarketValue > 0 ? sliceValue / totalMarketValue * 100 : 0);
            })
            .OrderByDescending(a => a.MarketValueBase)
            .ToList();
    }

    private static PortfolioTransactionDto ToDto(PortfolioTransaction t) => new(
        t.Id,
        t.Asset.Symbol,
        t.Asset.Name,
        t.Asset.Type.ToString(),
        t.Side.ToString(),
        t.Quantity,
        t.PricePerUnit,
        t.FeeAmount,
        t.Asset.QuoteCurrency,
        t.ExecutedAt,
        t.Note);
}
