namespace Vistex.Application.Portfolio.Dtos;

public sealed record PortfolioTransactionDto(
    Guid Id,
    string Symbol,
    string AssetName,
    string AssetType,
    string Side,
    decimal Quantity,
    decimal PricePerUnit,
    decimal FeeAmount,
    string QuoteCurrency,
    DateTimeOffset ExecutedAt,
    string? Note);

/// <summary>
/// An open position derived from the transaction ledger (average-cost method).
/// Native fields are in the asset's own quote currency; *Base fields are converted
/// to the portfolio's reporting currency (TRY) so mixed-currency holdings can be summed.
/// </summary>
public sealed record HoldingDto(
    string Symbol,
    string AssetName,
    string AssetType,
    string QuoteCurrency,
    decimal Quantity,
    decimal AverageCost,
    decimal CostBasis,
    decimal CurrentPrice,
    decimal MarketValue,
    decimal UnrealizedPnl,
    decimal? UnrealizedPnlPercent,
    decimal RealizedPnl,
    decimal? DayChangePercent,
    decimal DayChangeValue,
    decimal MarketValueBase,
    decimal UnrealizedPnlBase,
    decimal DayChangeValueBase,
    bool IsPriceStale,
    decimal FxRateToBase);

/// <summary>
/// One slice of an allocation breakdown. <see cref="Key"/> is generic on purpose — the
/// same shape backs allocation by asset class ("Equity"), by symbol ("AAPL") and by
/// quote currency ("USD"); only the grouping key changes.
/// </summary>
public sealed record AllocationSliceDto(
    string Key,
    decimal MarketValueBase,
    decimal Percent);

public sealed record PortfolioSummaryDto(
    string BaseCurrency,
    decimal TotalMarketValue,
    decimal TotalCostBasis,
    decimal TotalUnrealizedPnl,
    decimal? TotalUnrealizedPnlPercent,
    decimal TotalRealizedPnl,
    decimal TotalDayChangeValue,
    decimal? TotalDayChangePercent,
    int HoldingsCount,
    IReadOnlyList<AllocationSliceDto> AllocationByClass,
    IReadOnlyList<AllocationSliceDto> AllocationByAsset,
    IReadOnlyList<AllocationSliceDto> AllocationByCurrency,
    IReadOnlyList<HoldingDto> Holdings);

/// <summary>One point on the portfolio performance curve — total value at a point in time.</summary>
public sealed record PortfolioPerformancePointDto(DateTimeOffset TimestampUtc, decimal TotalValueBase);

/// <summary>
/// <see cref="Coverage"/> is "Empty" when there are no transactions yet, "Partial" when the
/// requested window couldn't be fully backed by real data (portfolio didn't exist that far
/// back, or some segment had to fall back to a less-precise-but-still-real price source —
/// see <see cref="PortfolioPerformanceService"/>), and "Full" otherwise.
/// </summary>
public sealed record PortfolioPerformanceDto(
    string Range,
    string BaseCurrency,
    string Coverage,
    IReadOnlyList<PortfolioPerformancePointDto> Points);
