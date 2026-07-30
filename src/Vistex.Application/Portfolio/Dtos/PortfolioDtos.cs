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

/// <summary>An open position; native fields are in the asset's quote currency, *Base fields are converted to the reporting currency.</summary>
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

/// <summary>One slice of an allocation breakdown, grouped by class, symbol, or currency depending on caller.</summary>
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

/// <summary>Coverage is "Empty" (no transactions), "Partial" (some fallback data used), or "Full".</summary>
public sealed record PortfolioPerformanceDto(
    string Range,
    string BaseCurrency,
    string Coverage,
    IReadOnlyList<PortfolioPerformancePointDto> Points);
