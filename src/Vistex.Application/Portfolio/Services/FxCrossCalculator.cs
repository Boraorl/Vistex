namespace Vistex.Application.Portfolio.Services;

/// <summary>Pure TRY/USD/EUR cross-rate math shared by <see cref="PortfolioService"/> and <see cref="PortfolioPerformanceService"/>.</summary>
public static class FxCrossCalculator
{
    /// <summary>Resolves the multiplier converting a value from quoteCurrency to baseCurrency; defaults to 1 if unknown.</summary>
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
