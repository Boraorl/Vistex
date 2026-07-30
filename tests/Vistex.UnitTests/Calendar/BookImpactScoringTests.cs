using Vistex.Application.Calendar;
using Vistex.Application.Calendar.Dtos;
using Vistex.Application.Calendar.Rules;
using Vistex.Application.Market.Catalog;

namespace Vistex.UnitTests.Calendar;

public sealed class BookImpactScoringTests
{
    private static RelevanceScoringEngine CreateEngine()
        => new(
        [
            new CurrencyMatchRule(),
            new FedRule(),
            new InflationRule(),
            new EmploymentRule(),
            new CentralBankRule(),
            new OilRule(),
            new CryptoRule(),
            new GdpRule(),
            new HighImpactRule(),
            new Upcoming24HoursRule(),
            new AffectedSymbolRule()
        ]);

    private static AssetDefinition Asset(string symbol)
        => AssetCatalog.All.First(a => a.Symbol == symbol);

    private static EconomicEventDto Evt(
        string currency,
        string title,
        EconomicImpact impact,
        EconomicEventType type,
        DateTimeOffset? when = null)
        => new(
            "id",
            when ?? DateTimeOffset.UtcNow.AddHours(2),
            currency,
            title,
            impact,
            type,
            null,
            null,
            null,
            null);

    [Fact]
    public void Book_weighted_impact_prefers_usd_fed_over_boj_for_mixed_book()
    {
        var engine = CreateEngine();
        var now = DateTimeOffset.UtcNow;

        // Rough weights matching a typical demo book: AAPL ~48%, BTC ~47%, THYAO ~5%.
        var weights = new (string Symbol, decimal W)[]
        {
            ("AAPL", 0.48m),
            ("BTCUSD", 0.47m),
            ("THYAO", 0.05m),
        };

        decimal ScoreBook(EconomicEventDto evt)
        {
            decimal total = 0;
            foreach (var (symbol, w) in weights)
            {
                total += w * engine.Score(Asset(symbol), evt, now).Relevance;
            }

            return total;
        }

        var fed = ScoreBook(
            Evt("USD", "Fed Interest Rate Decision", EconomicImpact.High, EconomicEventType.Rates, now.AddHours(2)));
        var boj = ScoreBook(
            Evt("JPY", "BOJ Policy Rate", EconomicImpact.High, EconomicEventType.Rates, now.AddHours(2)));

        Assert.True(fed >= 40, $"fed book impact={fed}");
        Assert.True(boj < 40, $"boj book impact={boj}");
        Assert.True(fed > boj * 2, $"fed={fed} boj={boj}");
    }

    [Fact]
    public void Aapl_gets_usd_macro_on_asset_page_threshold()
    {
        var engine = CreateEngine();
        var now = DateTimeOffset.UtcNow;
        var result = engine.Score(
            Asset("AAPL"),
            Evt("USD", "Fed Interest Rate Decision", EconomicImpact.High, EconomicEventType.Rates, now.AddHours(2)),
            now);

        Assert.True(result.Relevance >= 55, $"AAPL fed score={result.Relevance}");
        Assert.Contains("CurrencyMatch", result.MatchedRules);
    }
}
