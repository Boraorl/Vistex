using Vistex.Application.Calendar;

namespace Vistex.UnitTests.Calendar;

public sealed class EconomicImpactNormalizerTests
{
    [Theory]
    [InlineData("High", EconomicImpact.High)]
    [InlineData("HIGH", EconomicImpact.High)]
    [InlineData("high", EconomicImpact.High)]
    [InlineData("High Impact", EconomicImpact.High)]
    [InlineData("Red", EconomicImpact.High)]
    [InlineData("Medium", EconomicImpact.Medium)]
    [InlineData("med", EconomicImpact.Medium)]
    [InlineData("Orange", EconomicImpact.Medium)]
    [InlineData("Low", EconomicImpact.Low)]
    [InlineData("low", EconomicImpact.Low)]
    [InlineData("", EconomicImpact.Low)]
    [InlineData(null, EconomicImpact.Low)]
    [InlineData("unknown", EconomicImpact.Low)]
    public void Parse_normalizes_provider_variants(string? raw, EconomicImpact expected)
    {
        Assert.Equal(expected, EconomicImpactNormalizer.Parse(raw));
    }
}
