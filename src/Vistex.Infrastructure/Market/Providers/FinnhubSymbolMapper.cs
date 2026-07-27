namespace Vistex.Infrastructure.Market.Providers;

public static class FinnhubSymbolMapper
{
    public static string ToFinnhub(string catalogSymbol)
        => catalogSymbol switch
        {
            "BRK-B" => "BRK.B",
            _ => catalogSymbol
        };

    public static string ToCatalog(string finnhubSymbol)
        => finnhubSymbol switch
        {
            "BRK.B" => "BRK-B",
            _ => finnhubSymbol
        };
}
