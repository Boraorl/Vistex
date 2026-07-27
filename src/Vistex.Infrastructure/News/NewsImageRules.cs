namespace Vistex.Infrastructure.News;

/// <summary>
/// Filters publisher placeholder / tiny thumbs that look broken when blown up
/// in the UI (e.g. Investing.com <c>world_news_*_108x81.jpg</c>).
/// </summary>
public static class NewsImageRules
{
    public static string? Sanitize(string? imageUrl)
        => IsUnusable(imageUrl) ? null : imageUrl?.Trim();

    public static bool IsUnusable(string? imageUrl)
    {
        if (string.IsNullOrWhiteSpace(imageUrl))
        {
            return true;
        }

        var url = imageUrl.Trim();
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
        {
            return true;
        }

        var path = uri.AbsolutePath;
        if (path.Contains("world_news", StringComparison.OrdinalIgnoreCase)
            || path.Contains("no_image", StringComparison.OrdinalIgnoreCase)
            || path.Contains("placeholder", StringComparison.OrdinalIgnoreCase)
            || path.Contains("default-news", StringComparison.OrdinalIgnoreCase)
            || path.Contains("_108x81", StringComparison.OrdinalIgnoreCase)
            || path.Contains("_100x75", StringComparison.OrdinalIgnoreCase)
            || path.Contains("_80x60", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return false;
    }
}
