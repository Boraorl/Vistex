using Vistex.Application.Calendar;
using Vistex.Application.Calendar.Dtos;
using Vistex.Application.Calendar.Rules;
using Vistex.Application.Market.Catalog;

namespace Vistex.UnitTests.Calendar;

public sealed class RelatedCalendarEngineScoringTests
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
    public void Btc_fed_high_matches_expected_rules_and_passes_threshold()
    {
        var engine = CreateEngine();
        var now = DateTimeOffset.UtcNow;
        var result = engine.Score(
            Asset("BTCUSD"),
            Evt("USD", "Fed Interest Rate Decision", EconomicImpact.High, EconomicEventType.Rates, now.AddHours(2)),
            now);

        Assert.True(result.Relevance >= 55, $"score={result.Relevance}");
        Assert.Contains("CurrencyMatch", result.MatchedRules);
        Assert.Contains("FedRule", result.MatchedRules);
        Assert.Contains("HighImpact", result.MatchedRules);
        Assert.Contains("Upcoming24Hours", result.MatchedRules);
    }

    [Fact]
    public void Btc_unknown_usd_high_can_still_pass_via_currency_and_impact()
    {
        var engine = CreateEngine();
        var now = DateTimeOffset.UtcNow;
        var result = engine.Score(
            Asset("BTCUSD"),
            Evt("USD", "Bank Holiday", EconomicImpact.High, EconomicEventType.Unknown, now.AddHours(2)),
            now);

        Assert.Contains("CurrencyMatch", result.MatchedRules);
        Assert.DoesNotContain("FedRule", result.MatchedRules);
        Assert.True(result.Relevance >= 55, $"Unknown should still rank via CurrencyMatch; score={result.Relevance}");
    }

    [Fact]
    public void Btc_rejects_unrelated_foreign_retail()
    {
        var engine = CreateEngine();
        var now = DateTimeOffset.UtcNow;
        var result = engine.Score(
            Asset("BTCUSD"),
            Evt("NZD", "Retail Sales m/m", EconomicImpact.Low, EconomicEventType.Retail, now.AddHours(2)),
            now);

        Assert.True(result.Relevance < 55, $"score={result.Relevance}");
    }

    [Fact]
    public void Btc_rejects_boj_policy_rate_despite_high_impact()
    {
        var engine = CreateEngine();
        var now = DateTimeOffset.UtcNow;
        var result = engine.Score(
            Asset("BTCUSD"),
            Evt("JPY", "BOJ Policy Rate", EconomicImpact.High, EconomicEventType.Rates, now.AddHours(2)),
            now);

        Assert.DoesNotContain("FedRule", result.MatchedRules);
        Assert.DoesNotContain("CurrencyMatch", result.MatchedRules);
        Assert.True(result.Relevance < 55, $"BOJ must not qualify for BTC book; score={result.Relevance} rules={string.Join(',', result.MatchedRules)}");
    }

    [Fact]
    public void Btc_still_ranks_usd_fed_rates()
    {
        var engine = CreateEngine();
        var now = DateTimeOffset.UtcNow;
        var result = engine.Score(
            Asset("BTCUSD"),
            Evt("USD", "Fed Interest Rate Decision", EconomicImpact.High, EconomicEventType.Rates, now.AddHours(2)),
            now);

        Assert.Contains("FedRule", result.MatchedRules);
        Assert.True(result.Relevance >= 55);
    }

    [Fact]
    public void Wti_ranks_inventory_above_usd_rates()
    {
        var engine = CreateEngine();
        var now = DateTimeOffset.UtcNow;
        var inventory = engine.Score(
            Asset("WTIUSD"),
            Evt("USD", "Crude Oil Inventories", EconomicImpact.High, EconomicEventType.Inventory, now.AddHours(2)),
            now);
        var fed = engine.Score(
            Asset("WTIUSD"),
            Evt("USD", "Fed Interest Rate Decision", EconomicImpact.High, EconomicEventType.Rates, now.AddHours(2)),
            now);

        Assert.Contains("OilRule", inventory.MatchedRules);
        Assert.True(inventory.Relevance > fed.Relevance, $"inventory={inventory.Relevance} fed={fed.Relevance}");
    }

    [Fact]
    public void Forex_pair_prefers_own_currency_over_distant_fx()
    {
        var engine = CreateEngine();
        var now = DateTimeOffset.UtcNow;
        var eur = engine.Score(
            Asset("EURTRY"),
            Evt("EUR", "ECB Interest Rate Decision", EconomicImpact.High, EconomicEventType.Rates, now.AddHours(2)),
            now);
        var nzd = engine.Score(
            Asset("EURTRY"),
            Evt("NZD", "Retail Sales m/m", EconomicImpact.High, EconomicEventType.Retail, now.AddHours(2)),
            now);

        Assert.True(eur.Relevance >= 55);
        Assert.True(nzd.Relevance < 55, $"nzd={nzd.Relevance}");
        Assert.True(eur.Relevance > nzd.Relevance);
    }
}
