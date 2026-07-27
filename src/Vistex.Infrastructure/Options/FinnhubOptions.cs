namespace Vistex.Infrastructure.Options;

public sealed class FinnhubOptions
{
    public const string SectionName = "Finnhub";

    public string ApiKey { get; set; } = string.Empty;

    /// <summary>REST snapshot interval for DB persistence (WebSocket handles live UI).</summary>
    public int RestIngestionIntervalSeconds { get; set; } = 60;
}
