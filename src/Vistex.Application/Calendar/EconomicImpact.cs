namespace Vistex.Application.Calendar;

/// <summary>Normalized calendar impact. Providers may send mixed casing / synonyms.</summary>
public enum EconomicImpact
{
    Low = 0,
    Medium = 1,
    High = 2
}

public static class EconomicImpactNormalizer
{
    public static EconomicImpact Parse(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return EconomicImpact.Low;
        }

        var value = raw.Trim();
        if (value.Equals("High", StringComparison.OrdinalIgnoreCase)
            || value.Equals("High Impact", StringComparison.OrdinalIgnoreCase)
            || value.Equals("Red", StringComparison.OrdinalIgnoreCase))
        {
            return EconomicImpact.High;
        }

        if (value.Equals("Medium", StringComparison.OrdinalIgnoreCase)
            || value.Equals("Med", StringComparison.OrdinalIgnoreCase)
            || value.Equals("Orange", StringComparison.OrdinalIgnoreCase)
            || value.Equals("Moderate", StringComparison.OrdinalIgnoreCase))
        {
            return EconomicImpact.Medium;
        }

        return EconomicImpact.Low;
    }
}
