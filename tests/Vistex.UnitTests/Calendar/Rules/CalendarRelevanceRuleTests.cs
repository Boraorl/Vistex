using Vistex.Application.Calendar;
using Vistex.Application.Calendar.Dtos;
using Vistex.Application.Calendar.Rules;
using Vistex.Application.Market.Catalog;

namespace Vistex.UnitTests.Calendar.Rules;

internal static class RuleTestHelpers
{
    public static AssetDefinition Asset(string symbol)
        => AssetCatalog.All.First(a => a.Symbol == symbol);

    public static EconomicEventDto Evt(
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
}

public sealed class FedRuleTests
{
    private readonly FedRule _rule = new();

    [Fact]
    public void Scores_rates_for_btc()
    {
        var points = _rule.Evaluate(
            RuleTestHelpers.Asset("BTCUSD"),
            RuleTestHelpers.Evt("USD", "Fed Interest Rate Decision", EconomicImpact.High, EconomicEventType.Rates),
            DateTimeOffset.UtcNow);

        Assert.Equal(30, points);
    }

    [Fact]
    public void Ignores_boj_rates_for_btc()
    {
        var points = _rule.Evaluate(
            RuleTestHelpers.Asset("BTCUSD"),
            RuleTestHelpers.Evt("JPY", "BOJ Policy Rate", EconomicImpact.High, EconomicEventType.Rates),
            DateTimeOffset.UtcNow);

        Assert.Equal(0, points);
    }

    [Fact]
    public void Ignores_non_rates()
    {
        var points = _rule.Evaluate(
            RuleTestHelpers.Asset("BTCUSD"),
            RuleTestHelpers.Evt("USD", "Core CPI m/m", EconomicImpact.High, EconomicEventType.Cpi),
            DateTimeOffset.UtcNow);

        Assert.Equal(0, points);
    }

    [Fact]
    public void Scores_lower_for_oil_than_crypto()
    {
        var oil = _rule.Evaluate(
            RuleTestHelpers.Asset("WTIUSD"),
            RuleTestHelpers.Evt("USD", "Federal Funds Rate", EconomicImpact.High, EconomicEventType.Rates),
            DateTimeOffset.UtcNow);
        var crypto = _rule.Evaluate(
            RuleTestHelpers.Asset("BTCUSD"),
            RuleTestHelpers.Evt("USD", "Federal Funds Rate", EconomicImpact.High, EconomicEventType.Rates),
            DateTimeOffset.UtcNow);

        Assert.True(oil > 0);
        Assert.True(crypto > oil);
    }
}

public sealed class InflationRuleTests
{
    private readonly InflationRule _rule = new();

    [Fact]
    public void Scores_cpi_for_gold()
    {
        Assert.Equal(30, _rule.Evaluate(
            RuleTestHelpers.Asset("XAUUSD"),
            RuleTestHelpers.Evt("USD", "Core CPI m/m", EconomicImpact.High, EconomicEventType.Cpi),
            DateTimeOffset.UtcNow));
    }

    [Fact]
    public void Ignores_non_cpi()
    {
        Assert.Equal(0, _rule.Evaluate(
            RuleTestHelpers.Asset("XAUUSD"),
            RuleTestHelpers.Evt("USD", "NFP", EconomicImpact.High, EconomicEventType.Employment),
            DateTimeOffset.UtcNow));
    }
}

public sealed class EmploymentRuleTests
{
    private readonly EmploymentRule _rule = new();

    [Fact]
    public void Scores_employment_for_forex()
    {
        Assert.Equal(28, _rule.Evaluate(
            RuleTestHelpers.Asset("EURTRY"),
            RuleTestHelpers.Evt("EUR", "Spanish Unemployment Rate", EconomicImpact.Low, EconomicEventType.Employment),
            DateTimeOffset.UtcNow));
    }
}

public sealed class OilRuleTests
{
    private readonly OilRule _rule = new();

    [Fact]
    public void Scores_crude_inventories_for_wti()
    {
        Assert.Equal(35, _rule.Evaluate(
            RuleTestHelpers.Asset("WTIUSD"),
            RuleTestHelpers.Evt("USD", "Crude Oil Inventories", EconomicImpact.Low, EconomicEventType.Inventory),
            DateTimeOffset.UtcNow));
    }

    [Fact]
    public void Ignores_oil_events_for_btc()
    {
        Assert.Equal(0, _rule.Evaluate(
            RuleTestHelpers.Asset("BTCUSD"),
            RuleTestHelpers.Evt("USD", "Crude Oil Inventories", EconomicImpact.Low, EconomicEventType.Inventory),
            DateTimeOffset.UtcNow));
    }

    [Fact]
    public void Scores_natural_gas_storage_for_ng()
    {
        Assert.Equal(35, _rule.Evaluate(
            RuleTestHelpers.Asset("NGUSD"),
            RuleTestHelpers.Evt("USD", "Natural Gas Storage", EconomicImpact.Low, EconomicEventType.Inventory),
            DateTimeOffset.UtcNow));
    }
}

public sealed class CryptoRuleTests
{
    private readonly CryptoRule _rule = new();

    [Fact]
    public void Scores_crypto_event_type()
    {
        Assert.Equal(35, _rule.Evaluate(
            RuleTestHelpers.Asset("BTCUSD"),
            RuleTestHelpers.Evt("USD", "Bitcoin Spot ETF Decision", EconomicImpact.High, EconomicEventType.Crypto),
            DateTimeOffset.UtcNow));
    }

    [Fact]
    public void Scores_keyword_even_if_type_unknown()
    {
        Assert.Equal(35, _rule.Evaluate(
            RuleTestHelpers.Asset("ETHUSD"),
            RuleTestHelpers.Evt("USD", "SEC crypto hearing", EconomicImpact.Medium, EconomicEventType.Unknown),
            DateTimeOffset.UtcNow));
    }

    [Fact]
    public void Ignores_non_crypto_assets()
    {
        Assert.Equal(0, _rule.Evaluate(
            RuleTestHelpers.Asset("EURTRY"),
            RuleTestHelpers.Evt("USD", "Bitcoin Spot ETF Decision", EconomicImpact.High, EconomicEventType.Crypto),
            DateTimeOffset.UtcNow));
    }
}

public sealed class CurrencyMatchRuleTests
{
    private readonly CurrencyMatchRule _rule = new();

    [Fact]
    public void Forex_primary_currency_scores_40()
    {
        Assert.Equal(40, _rule.Evaluate(
            RuleTestHelpers.Asset("EURTRY"),
            RuleTestHelpers.Evt("EUR", "ECB Rate", EconomicImpact.High, EconomicEventType.Rates),
            DateTimeOffset.UtcNow));
    }

    [Fact]
    public void Distant_fx_currency_scores_zero()
    {
        Assert.Equal(0, _rule.Evaluate(
            RuleTestHelpers.Asset("EURTRY"),
            RuleTestHelpers.Evt("NZD", "Retail Sales", EconomicImpact.High, EconomicEventType.Retail),
            DateTimeOffset.UtcNow));
    }
}

public sealed class HighImpactRuleTests
{
    private readonly HighImpactRule _rule = new();

    [Theory]
    [InlineData(EconomicImpact.High, 20)]
    [InlineData(EconomicImpact.Medium, 10)]
    [InlineData(EconomicImpact.Low, 0)]
    public void Maps_impact(EconomicImpact impact, int expected)
    {
        Assert.Equal(expected, _rule.Evaluate(
            RuleTestHelpers.Asset("BTCUSD"),
            RuleTestHelpers.Evt("USD", "Anything", impact, EconomicEventType.Unknown),
            DateTimeOffset.UtcNow));
    }
}
