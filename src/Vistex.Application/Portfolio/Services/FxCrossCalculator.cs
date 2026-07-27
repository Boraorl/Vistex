namespace Vistex.Application.Portfolio.Services;

/// <summary>
/// Pure TRY/USD/EUR cross-rate math shared by <see cref="PortfolioService"/> (live rates)
/// and <see cref="PortfolioPerformanceService"/> (historical rates) — every catalog asset
/// is quoted in either TRY or USD, so only these pairs are ever exercised in practice.
/// Extracted so both services apply the exact same conversion rule regardless of whether
/// the USDTRY/EURTRY inputs came from a live quote or a historical bucket.
/// </summary>
public static class FxCrossCalculator
{
    /// <summary>
    /// Resolves the multiplier that converts a value in <paramref name="quoteCurrency"/>
    /// into <paramref name="baseCurrency"/>. Unknown/missing rates default to 1 (i.e. "no
    /// conversion") defensively, so an unexpected quote currency or a not-yet-available
    /// rate can never throw or corrupt totals.
    /// </summary>
    public static decimal ResolveRateToBase(
        string quoteCurrency,
        string baseCurrency,
        decimal? usdTryRate,
        decimal? eurTryRate)
    {
        if (quoteCurrency.Equals(baseCurrency, StringComparison.OrdinalIgnoreCase))
        {
            return 1m;
        }

        var quote = quoteCurrency.ToUpperInvariant();
        var target = baseCurrency.ToUpperInvariant();

        return (quote, target) switch
        {
            ("TRY", "USD") => usdTryRate is > 0m ? 1m / usdTryRate.Value : 1m,
            ("TRY", "EUR") => eurTryRate is > 0m ? 1m / eurTryRate.Value : 1m,
            ("USD", "TRY") => usdTryRate ?? 1m,
            ("EUR", "TRY") => eurTryRate ?? 1m,
            // Cross via TRY: 1 USD = usdTryRate TRY, 1 EUR = eurTryRate TRY,
            // so 1 USD = usdTryRate / eurTryRate EUR (and vice-versa).
            ("USD", "EUR") => usdTryRate is > 0m && eurTryRate is > 0m
                ? usdTryRate.Value / eurTryRate.Value
                : 1m,
            ("EUR", "USD") => usdTryRate is > 0m && eurTryRate is > 0m
                ? eurTryRate.Value / usdTryRate.Value
                : 1m,
            _ => 1m,
        };
    }
}
