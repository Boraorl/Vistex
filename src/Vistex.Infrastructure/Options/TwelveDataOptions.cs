namespace Vistex.Infrastructure.Options;

/// <summary>
/// Twelve Data Basic (free): 800 API credits/day, 8 HTTP requests/minute.
/// Quote cost = 1 credit × symbol (comma batch does not discount).
/// Channels: currencies (30), BIST (30), commodities (15) = 75 symbols.
/// Shares 300+300+150 = 750 → each channel ~8640s (~2.4h) between refreshes.
/// </summary>
public sealed class TwelveDataOptions
{
    public const string SectionName = "TwelveData";

    public string ApiKey { get; set; } = string.Empty;

    /// <summary>Daily credit ceiling (Basic = 800; keep margin).</summary>
    public int DailyCreditBudget { get; set; } = 750;

    public int ForexCreditShare { get; set; } = 300;

    public int BistCreditShare { get; set; } = 300;

    public int CommodityCreditShare { get; set; } = 150;

    public int ForexIntervalSeconds { get; set; } = 8640;

    public int BistIntervalSeconds { get; set; } = 8640;

    public int CommodityIntervalSeconds { get; set; } = 8640;

    public int MaxRequestsPerMinute { get; set; } = 8;

    public static int ComputeIntervalSeconds(int symbolCount, int creditBudgetForChannel)
    {
        if (symbolCount <= 0 || creditBudgetForChannel <= 0)
        {
            return 3600;
        }

        return (int)Math.Ceiling(symbolCount * 86400.0 / creditBudgetForChannel);
    }

    public void ApplyComputedIntervals(int forexSymbols, int bistSymbols, int commoditySymbols)
    {
        ForexIntervalSeconds = ComputeIntervalSeconds(forexSymbols, ForexCreditShare);
        BistIntervalSeconds = ComputeIntervalSeconds(bistSymbols, BistCreditShare);
        CommodityIntervalSeconds = ComputeIntervalSeconds(commoditySymbols, CommodityCreditShare);
    }
}
