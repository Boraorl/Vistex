namespace Vistex.Infrastructure.Options;

public sealed class CoinGeckoOptions
{
    public const string SectionName = "CoinGecko";

    /// <summary>Demo API key (header x-cg-demo-api-key). Optional but recommended.</summary>
    public string ApiKey { get; set; } = string.Empty;
}
