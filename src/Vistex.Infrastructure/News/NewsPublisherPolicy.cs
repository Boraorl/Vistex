namespace Vistex.Infrastructure.News;

/// <summary>
/// Publishers that allow RSS headlines but block (or paywall) full-page scraping.
/// These should not dominate the in-app reader with empty detail pages.
/// </summary>
public static class NewsPublisherPolicy
{
    private static readonly HashSet<string> HiddenSources = new(StringComparer.OrdinalIgnoreCase)
    {
        "Investing.com",
    };

    public static bool IsHiddenFromFeed(string? source)
        => !string.IsNullOrWhiteSpace(source) && HiddenSources.Contains(source.Trim());

    public static bool IsListableUrl(string? url)
    {
        if (string.IsNullOrWhiteSpace(url) || !Uri.TryCreate(url, UriKind.Absolute, out var uri))
        {
            return false;
        }

        var path = uri.AbsolutePath;
        return !(
            path.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase)
            || path.EndsWith(".jpeg", StringComparison.OrdinalIgnoreCase)
            || path.EndsWith(".png", StringComparison.OrdinalIgnoreCase)
            || path.EndsWith(".webp", StringComparison.OrdinalIgnoreCase)
            || path.EndsWith(".gif", StringComparison.OrdinalIgnoreCase)
            || path.EndsWith(".svg", StringComparison.OrdinalIgnoreCase));
    }

    public static bool ShouldSkipFullTextFetch(string? url)
    {
        if (string.IsNullOrWhiteSpace(url) || !Uri.TryCreate(url, UriKind.Absolute, out var uri))
        {
            return true;
        }

        var host = uri.Host.ToLowerInvariant();
        if (host.StartsWith("www.", StringComparison.Ordinal))
        {
            host = host["www.".Length..];
        }

        return host is "investing.com" or "wsj.com" or "marketwatch.com" or "ft.com";
    }
}
