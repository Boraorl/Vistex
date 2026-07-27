using System.Text;

namespace Vistex.Application.News.Deduplication;

public static class UrlNormalizer
{
    private static readonly string[] TrackingParamPrefixes = ["utm_", "mod", "ref", "src", "cmpid", "icid"];

    public static string Normalize(string rawUrl)
    {
        if (!Uri.TryCreate(rawUrl.Trim(), UriKind.Absolute, out var uri))
        {
            return rawUrl.Trim().ToLowerInvariant();
        }

        var host = uri.Host.ToLowerInvariant();
        if (host.StartsWith("www.", StringComparison.Ordinal))
        {
            host = host[4..];
        }

        var path = uri.AbsolutePath.TrimEnd('/').ToLowerInvariant();

        var keptQuery = ParseKeptQuery(uri.Query);

        var builder = new StringBuilder(host).Append(path);
        if (keptQuery.Count > 0)
        {
            builder.Append('?').Append(string.Join('&', keptQuery));
        }

        return builder.ToString();
    }

    private static List<string> ParseKeptQuery(string query)
    {
        if (string.IsNullOrEmpty(query))
        {
            return [];
        }

        var pairs = query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries);
        var kept = new List<string>();

        foreach (var pair in pairs)
        {
            var key = pair.Split('=')[0].ToLowerInvariant();
            if (TrackingParamPrefixes.Any(prefix => key.StartsWith(prefix, StringComparison.Ordinal)))
            {
                continue;
            }

            kept.Add(pair.ToLowerInvariant());
        }

        kept.Sort(StringComparer.Ordinal);
        return kept;
    }
}
