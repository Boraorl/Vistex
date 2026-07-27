using Vistex.Application.News.Dtos;

namespace Vistex.Infrastructure.News;

/// <summary>
/// Builds coverage metadata for a canonical article from its duplicate rows.
/// </summary>
public static class NewsCoverageBuilder
{
    public static (int SourceCount, IReadOnlyList<NewsSourceRefDto> AlsoReportedBy) Build(
        string primarySource,
        IEnumerable<(string Source, string Url, DateTimeOffset PublishedAt)> duplicates)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            primarySource.Trim()
        };

        var also = new List<NewsSourceRefDto>();
        foreach (var dup in duplicates.OrderBy(d => d.PublishedAt))
        {
            var source = dup.Source.Trim();
            if (string.IsNullOrWhiteSpace(source) || !seen.Add(source))
            {
                continue;
            }

            if (string.IsNullOrWhiteSpace(dup.Url) || !NewsPublisherPolicy.IsListableUrl(dup.Url))
            {
                continue;
            }

            also.Add(new NewsSourceRefDto(source, dup.Url.Trim(), dup.PublishedAt));
        }

        return (1 + also.Count, also);
    }
}
