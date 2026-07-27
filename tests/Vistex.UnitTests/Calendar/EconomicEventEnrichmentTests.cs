using Vistex.Application.Calendar;
using Vistex.Application.Calendar.Dtos;
using Vistex.Application.Market.Catalog;
using Vistex.Domain.Enums;

namespace Vistex.UnitTests.Calendar;

public sealed class EconomicEventTypeClassifierTests
{
    [Theory]
    [InlineData("Fed Interest Rate Decision", EconomicEventType.Rates)]
    [InlineData("Core CPI m/m", EconomicEventType.Cpi)]
    [InlineData("GDP q/q", EconomicEventType.Gdp)]
    [InlineData("Services PMI", EconomicEventType.Pmi)]
    [InlineData("Non-Farm Employment Change", EconomicEventType.Employment)]
    [InlineData("Existing Home Sales", EconomicEventType.Housing)]
    [InlineData("Retail Sales m/m", EconomicEventType.Retail)]
    [InlineData("Trade Balance", EconomicEventType.Trade)]
    [InlineData("Consumer Confidence", EconomicEventType.Consumer)]
    [InlineData("FOMC Minutes", EconomicEventType.Speech)]
    [InlineData("Crude Oil Inventories", EconomicEventType.Inventory)]
    [InlineData("OPEC Meeting", EconomicEventType.Energy)]
    [InlineData("Bitcoin Spot ETF Decision", EconomicEventType.Crypto)]
    [InlineData("Bank Holiday", EconomicEventType.Unknown)]
    public void Classify_maps_common_titles(string title, EconomicEventType expected)
    {
        Assert.Equal(expected, EconomicEventTypeClassifier.Classify(title));
    }

    [Fact]
    public void InferAffectedAssetClasses_energy_includes_commodity()
    {
        var classes = EconomicEventTypeClassifier.InferAffectedAssetClasses(EconomicEventType.Energy);
        Assert.Contains(AssetType.Commodity, classes);
    }
}

public sealed class EconomicSurpriseCalculatorTests
{
    [Theory]
    [InlineData("2.8%", "2.3%", EconomicSurprise.Beat)]
    [InlineData("2.1%", "2.3%", EconomicSurprise.Miss)]
    [InlineData("2.3%", "2.3%", EconomicSurprise.Inline)]
    [InlineData("58K", "55K", EconomicSurprise.Beat)]
    public void Compare_actual_vs_forecast(string actual, string forecast, EconomicSurprise expected)
    {
        Assert.Equal(expected, EconomicSurpriseCalculator.Compare(actual, forecast));
    }

    [Fact]
    public void Compare_returns_null_when_unparseable()
    {
        Assert.Null(EconomicSurpriseCalculator.Compare("N/A", "2.3%"));
        Assert.Null(EconomicSurpriseCalculator.Compare(null, "2.3%"));
    }
}

public sealed class EconomicOccurrenceIdTests
{
    [Fact]
    public void Build_is_stable_for_same_inputs()
    {
        var when = DateTimeOffset.Parse("2026-07-30T14:00:00Z", System.Globalization.CultureInfo.InvariantCulture);
        var a = EconomicOccurrenceId.Build("USD", EconomicEventType.Rates, when, "Fed Interest Rate Decision");
        var b = EconomicOccurrenceId.Build("USD", EconomicEventType.Rates, when, "Fed Interest Rate Decision");
        Assert.Equal(a, b);
        Assert.StartsWith("rates-usd-202607301400-", a);
    }
}
