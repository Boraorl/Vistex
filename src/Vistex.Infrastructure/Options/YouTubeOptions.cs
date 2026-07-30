namespace Vistex.Infrastructure.Options;

public sealed class YouTubeOptions
{
    public const string SectionName = "YouTube";

    public string ApiKey { get; set; } = string.Empty;

    /// <summary>Max Data API search.list calls per UTC day (free quota ~100).</summary>
    public int MaxApiSearchesPerDay { get; set; } = 90;

    public int CacheMinutes { get; set; } = 30;
}
