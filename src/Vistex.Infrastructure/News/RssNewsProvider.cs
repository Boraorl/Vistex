using System.Diagnostics;
using System.Globalization;
using System.ServiceModel.Syndication;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;
using Microsoft.Extensions.Logging;
using Vistex.Application.News.Interfaces;
using Vistex.Application.News.Models;

namespace Vistex.Infrastructure.News;

/// <summary>
/// Fetches every feed in <see cref="RssFeedCatalog"/>. A single feed failing
/// (dead link, temporary block, malformed XML) does not fail the whole provider —
/// it's logged and skipped so the other sources still get ingested.
/// </summary>
public sealed class RssNewsProvider(
    HttpClient httpClient,
    INewsProviderHealthStore healthStore,
    ILogger<RssNewsProvider> logger) : INewsSourceProvider
{
    private static readonly Regex ImgSrcRegex = new(
        @"<img[^>]+src\s*=\s*[""'](?<src>[^""']+)[""']",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex RssItemRegex = new(
        @"<item\b[\s\S]*?</item>",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly XNamespace MediaNs = "http://search.yahoo.com/mrss/";

    public string Name => "rss";

    public async Task<IReadOnlyList<RawNewsItem>> FetchAsync(
        CancellationToken cancellationToken = default)
    {
        var results = new List<RawNewsItem>();

        foreach (var feed in RssFeedCatalog.All)
        {
            var sw = Stopwatch.StartNew();
            try
            {
                var items = await FetchFeedAsync(feed, cancellationToken);
                sw.Stop();
                results.AddRange(items);
                await healthStore.RecordSuccessAsync(
                    feed.Source,
                    items.Count,
                    (int)sw.ElapsedMilliseconds,
                    cancellationToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                sw.Stop();
                logger.LogWarning(ex, "RSS feed {Source} failed, skipping", feed.Source);
                try
                {
                    await healthStore.RecordFailureAsync(
                        feed.Source,
                        ex.Message,
                        (int)sw.ElapsedMilliseconds,
                        cancellationToken);
                }
                catch (Exception healthEx) when (healthEx is not OperationCanceledException)
                {
                    logger.LogWarning(healthEx, "Failed to record health for {Source}", feed.Source);
                }
            }
        }

        if (results.Count == 0)
        {
            throw new InvalidOperationException("All RSS feeds failed or returned no items.");
        }

        return results;
    }

    private async Task<IReadOnlyList<RawNewsItem>> FetchFeedAsync(
        RssFeedDefinition feed,
        CancellationToken cancellationToken)
    {
        using var response = await httpClient.GetAsync(feed.Url, cancellationToken);
        response.EnsureSuccessStatusCode();

        var payload = await response.Content.ReadAsStringAsync(cancellationToken);
        // Some publishers prefix a BOM / blank line before <?xml …> (e.g. Doviz.com).
        payload = payload.TrimStart('\uFEFF', '\u200B', ' ', '\t', '\r', '\n');
        if (string.IsNullOrWhiteSpace(payload))
        {
            return [];
        }

        var now = DateTimeOffset.UtcNow;

        try
        {
            using var stringReader = new StringReader(payload);
            using var xmlReader = XmlReader.Create(stringReader, new XmlReaderSettings
            {
                DtdProcessing = DtdProcessing.Ignore,
                IgnoreComments = true,
                IgnoreProcessingInstructions = false,
                IgnoreWhitespace = true,
            });

            var syndicationFeed = SyndicationFeed.Load(xmlReader);
            if (syndicationFeed is null)
            {
                return ParseRssFallback(payload, feed, now);
            }

            var items = MapSyndicationItems(syndicationFeed, feed, now);
            return items.Count > 0 ? items : ParseRssFallback(payload, feed, now);
        }
        catch (XmlException ex)
        {
            // Broken-but-usable feeds (raw HTML inside <description>, etc.).
            logger.LogDebug(ex, "Strict RSS parse failed for {Source}; using fallback parser", feed.Source);
            return ParseRssFallback(payload, feed, now);
        }
    }

    private static IReadOnlyList<RawNewsItem> MapSyndicationItems(
        SyndicationFeed syndicationFeed,
        RssFeedDefinition feed,
        DateTimeOffset now)
    {
        return syndicationFeed.Items
            .Select(item =>
            {
                var link = item.Links
                    .Where(l => l.Uri is not null && !LooksLikeImageUrl(l.Uri.ToString()))
                    .Where(l =>
                        string.IsNullOrWhiteSpace(l.MediaType)
                        || l.MediaType.StartsWith("text/", StringComparison.OrdinalIgnoreCase)
                        || l.MediaType.Contains("html", StringComparison.OrdinalIgnoreCase))
                    .Select(l => l.Uri!.ToString())
                    .FirstOrDefault()
                    ?? item.Links
                        .Where(l => l.Uri is not null && !LooksLikeImageUrl(l.Uri.ToString()))
                        .Select(l => l.Uri!.ToString())
                        .FirstOrDefault();
                var title = item.Title?.Text;

                if (string.IsNullOrWhiteSpace(link) || string.IsNullOrWhiteSpace(title))
                {
                    return null;
                }

                var publishedAtRaw = item.PublishDate != default
                    ? item.PublishDate
                    : item.LastUpdatedTime != default
                        ? item.LastUpdatedTime
                        : now;

                // Npgsql only accepts UTC offsets for `timestamptz` columns; feeds report local offsets.
                var publishedAt = publishedAtRaw.ToUniversalTime();

                var summary = SanitizeSummary(item.Summary?.Text);
                if (string.IsNullOrWhiteSpace(summary)
                    && item.Content is TextSyndicationContent textContent)
                {
                    summary = SanitizeSummary(textContent.Text);
                }

                var imageUrl = NewsImageRules.Sanitize(ExtractImageUrl(item));

                return new RawNewsItem(
                    title.Trim(),
                    link.Trim(),
                    feed.Source,
                    publishedAt,
                    summary,
                    imageUrl);
            })
            .Where(item => item is not null)
            .Select(item => item!)
            .ToList();
    }

    /// <summary>
    /// Tolerant extractor for feeds that are not strict RSS/XML (common with TR publishers).
    /// Only emits real title/link pairs found in the payload — never invents headlines.
    /// </summary>
    private static IReadOnlyList<RawNewsItem> ParseRssFallback(
        string payload,
        RssFeedDefinition feed,
        DateTimeOffset now)
    {
        var results = new List<RawNewsItem>();
        foreach (Match itemMatch in RssItemRegex.Matches(payload))
        {
            var block = itemMatch.Value;
            var title = DecodeXmlText(ExtractTag(block, "title"));
            var link = DecodeXmlText(ExtractTag(block, "link"));
            if (string.IsNullOrWhiteSpace(title) || string.IsNullOrWhiteSpace(link))
            {
                continue;
            }

            if (!Uri.TryCreate(link.Trim(), UriKind.Absolute, out _)
                || LooksLikeImageUrl(link)
                || !NewsPublisherPolicy.IsListableUrl(link))
            {
                continue;
            }

            var summary = SanitizeSummary(DecodeXmlText(ExtractTag(block, "description")));
            if (string.IsNullOrWhiteSpace(summary))
            {
                summary = SanitizeSummary(DecodeXmlText(ExtractTag(block, "content:encoded")));
            }
            var publishedAt = now;
            var pubDate = DecodeXmlText(ExtractTag(block, "pubDate"));
            if (!string.IsNullOrWhiteSpace(pubDate)
                && DateTimeOffset.TryParse(pubDate, CultureInfo.InvariantCulture, DateTimeStyles.AllowWhiteSpaces, out var parsed))
            {
                publishedAt = parsed.ToUniversalTime();
            }

            var imageUrl = NewsImageRules.Sanitize(PickBestImageUrl(
                DecodeXmlText(ExtractTag(block, "image")),
                ExtractEnclosureUrl(block),
                ExtractMediaContentUrl(block),
                ExtractImageFromHtml(ExtractTag(block, "description"))));

            results.Add(new RawNewsItem(
                title.Trim(),
                link.Trim(),
                feed.Source,
                publishedAt,
                summary,
                imageUrl));
        }

        return results;
    }

    /// <summary>
    /// Prefer publisher-native image fields / enclosures over tiny HTML thumbs in descriptions.
    /// </summary>
    private static string? PickBestImageUrl(params string?[] candidates)
    {
        string? fallback = null;
        foreach (var candidate in candidates)
        {
            var sanitized = NewsImageRules.Sanitize(candidate);
            if (string.IsNullOrWhiteSpace(sanitized))
            {
                continue;
            }

            // Prefer non-thumb CDN sizes when both appear.
            if (!sanitized.Contains("/Cw160h90", StringComparison.OrdinalIgnoreCase)
                && !sanitized.Contains("_108x81", StringComparison.OrdinalIgnoreCase))
            {
                return sanitized;
            }

            fallback ??= sanitized;
        }

        return fallback;
    }

    private static string? ExtractTag(string block, string tagName)
    {
        var match = Regex.Match(
            block,
            $"<{tagName}\\b[^>]*>(?<body>[\\s\\S]*?)</{tagName}>",
            RegexOptions.IgnoreCase);
        return match.Success ? match.Groups["body"].Value : null;
    }

    private static string? ExtractEnclosureUrl(string block)
    {
        var match = Regex.Match(
            block,
            """<enclosure\b[^>]*\burl\s*=\s*["'](?<url>[^"']+)["']""",
            RegexOptions.IgnoreCase);
        return match.Success ? match.Groups["url"].Value : null;
    }

    private static string? ExtractMediaContentUrl(string block)
    {
        var match = Regex.Match(
            block,
            """<media:(?:content|thumbnail)\b[^>]*\burl\s*=\s*["'](?<url>[^"']+)["']""",
            RegexOptions.IgnoreCase);
        return match.Success ? match.Groups["url"].Value : null;
    }

    private static string? ExtractImageFromHtml(string? html)
    {
        if (string.IsNullOrWhiteSpace(html))
        {
            return null;
        }

        var match = ImgSrcRegex.Match(html);
        return match.Success ? match.Groups["src"].Value : null;
    }

    private static string? SanitizeSummary(string? summary)
    {
        if (string.IsNullOrWhiteSpace(summary))
        {
            return null;
        }

        summary = Regex.Replace(summary, "<[^>]+>", " ").Trim();
        summary = Regex.Replace(summary, @"\s+", " ").Trim();
        if (summary.Length > 400)
        {
            summary = summary[..397] + "...";
        }

        return string.IsNullOrWhiteSpace(summary) ? null : summary;
    }

    private static string? DecodeXmlText(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return value;
        }

        var trimmed = value.Trim();
        if (trimmed.StartsWith("<![CDATA[", StringComparison.OrdinalIgnoreCase)
            && trimmed.EndsWith("]]>", StringComparison.Ordinal))
        {
            trimmed = trimmed["<![CDATA[".Length..^3];
        }

        return System.Net.WebUtility.HtmlDecode(trimmed)?.Trim();
    }

    private static string? ExtractImageUrl(SyndicationItem item)
    {
        var candidates = new List<string?>();

        foreach (var link in item.Links)
        {
            if (link.Uri is null)
            {
                continue;
            }

            var mediaType = link.MediaType ?? string.Empty;
            if (mediaType.StartsWith("image/", StringComparison.OrdinalIgnoreCase)
                || (string.Equals(link.RelationshipType, "enclosure", StringComparison.OrdinalIgnoreCase)
                    && LooksLikeImageUrl(link.Uri.ToString())))
            {
                candidates.Add(link.Uri.ToString());
            }
        }

        foreach (var extension in item.ElementExtensions)
        {
            try
            {
                var element = extension.GetObject<XElement>();
                if (element is null)
                {
                    continue;
                }

                // Anadolu Ajansı: <image>https://cdnuploads.aa.com.tr/...</image>
                if (element.Name.LocalName.Equals("image", StringComparison.OrdinalIgnoreCase)
                    && !string.IsNullOrWhiteSpace(element.Value)
                    && Uri.TryCreate(element.Value.Trim(), UriKind.Absolute, out _))
                {
                    candidates.Insert(0, element.Value.Trim());
                }

                if (IsMediaImageElement(element))
                {
                    var url = element.Attribute("url")?.Value;
                    if (!string.IsNullOrWhiteSpace(url))
                    {
                        candidates.Add(url.Trim());
                    }
                }

                var nested = element
                    .Descendants()
                    .FirstOrDefault(IsMediaImageElement);
                var nestedUrl = nested?.Attribute("url")?.Value;
                if (!string.IsNullOrWhiteSpace(nestedUrl))
                {
                    candidates.Add(nestedUrl.Trim());
                }
            }
            catch
            {
                // Ignore malformed extension payloads from individual feeds.
            }
        }

        var html = item.Summary?.Text;
        if (item.Content is TextSyndicationContent textContent)
        {
            html = string.IsNullOrWhiteSpace(html) ? textContent.Text : html;
        }

        if (!string.IsNullOrWhiteSpace(html))
        {
            var match = ImgSrcRegex.Match(html);
            if (match.Success)
            {
                candidates.Add(match.Groups["src"].Value.Trim());
            }
        }

        return PickBestImageUrl(candidates.ToArray());
    }

    private static bool IsMediaImageElement(XElement element)
    {
        var local = element.Name.LocalName;
        if (!local.Equals("content", StringComparison.OrdinalIgnoreCase)
            && !local.Equals("thumbnail", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (element.Name.Namespace == MediaNs
            || element.Name.NamespaceName.Contains("media", StringComparison.OrdinalIgnoreCase))
        {
            var medium = element.Attribute("medium")?.Value;
            if (!string.IsNullOrWhiteSpace(medium)
                && !medium.Equals("image", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            var type = element.Attribute("type")?.Value ?? string.Empty;
            if (!string.IsNullOrWhiteSpace(type)
                && !type.StartsWith("image/", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            return true;
        }

        return false;
    }

    private static bool LooksLikeImageUrl(string url)
    {
        if (url.Contains("image", StringComparison.OrdinalIgnoreCase)
            || url.Contains("/img/", StringComparison.OrdinalIgnoreCase)
            || url.Contains("thumbnail", StringComparison.OrdinalIgnoreCase)
            || url.Contains("photo", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return url.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase)
            || url.EndsWith(".jpeg", StringComparison.OrdinalIgnoreCase)
            || url.EndsWith(".png", StringComparison.OrdinalIgnoreCase)
            || url.EndsWith(".webp", StringComparison.OrdinalIgnoreCase)
            || url.EndsWith(".gif", StringComparison.OrdinalIgnoreCase);
    }
}
