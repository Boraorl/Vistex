namespace Vistex.Infrastructure.News;

/// <summary>
/// Filters publisher placeholder / tiny thumbs that look broken when blown up
/// in the UI (e.g. Investing.com <c>world_news_*_108x81.jpg</c>).
/// Also normalizes known CDN resize tokens to a display-friendly size.
/// </summary>
public static class NewsImageRules
{
    public static string? Sanitize(string? imageUrl)
    {
        var normalized = Normalize(imageUrl);
        return IsUnusable(normalized) ? null : normalized;
    }

    /// <summary>
    /// Rewrites known publisher thumb tokens to a larger CDN variant when available.
    /// </summary>
    public static string? Normalize(string? imageUrl)
    {
        if (string.IsNullOrWhiteSpace(imageUrl))
        {
            return null;
        }

        var url = imageUrl.Trim();
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri)
            || uri.Scheme is not ("http" or "https"))
        {
            return null;
        }

        // Dünya Gazetesi: description embeds Cw160h90; enclosure/CDN also serves Cw1280h720.
        if (uri.Host.Contains("dunya.com", StringComparison.OrdinalIgnoreCase)
            && uri.AbsolutePath.Contains("/Cw160h90", StringComparison.OrdinalIgnoreCase))
        {
            var upgraded = uri.AbsolutePath.Replace("/Cw160h90", "/Cw1280h720", StringComparison.OrdinalIgnoreCase);
            return $"{uri.Scheme}://{uri.Authority}{upgraded}{uri.Query}";
        }

        return url;
    }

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
            || path.Contains("_80x60", StringComparison.OrdinalIgnoreCase)
            || path.Contains("/Cw160h90", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return false;
    }
}
