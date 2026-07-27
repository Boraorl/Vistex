namespace Vistex.Application.Calendar.Options;

public sealed class CalendarOptions
{
    public const string SectionName = "Calendar";

    /// <summary>Minimum relevance (0–100) for related-events inclusion.</summary>
    public int MinimumRelevance { get; set; } = 55;

    public int MaxResults { get; set; } = 8;

    /// <summary>Events within this window past release still count as live.</summary>
    public int LiveWindowMinutes { get; set; } = 5;

    /// <summary>
    /// When true, related API includes <c>matchedRules</c> for debug.
    /// Safe to disable in production — UI does not require it.
    /// </summary>
    public bool IncludeScoreBreakdown { get; set; } = true;
}
