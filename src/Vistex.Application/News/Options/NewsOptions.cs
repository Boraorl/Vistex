namespace Vistex.Application.News.Options;

public sealed class NewsOptions
{
    public const string SectionName = "News";

    public int IngestionIntervalSeconds { get; set; } = 30;

    /// <summary>Window used to detect duplicate coverage of the same story.</summary>
    public int DuplicateWindowHours { get; set; } = 48;

    /// <summary>Jaccard similarity threshold above which two headlines are treated as duplicates.</summary>
    public double DuplicateTitleThreshold { get; set; } = 0.6;

    public int MaxArticlesReturned { get; set; } = 60;
}
