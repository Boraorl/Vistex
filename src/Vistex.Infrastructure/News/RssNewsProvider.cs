using System.Diagnostics;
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

        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var xmlReader = XmlReader.Create(stream, new XmlReaderSettings { Async = true });

        var syndicationFeed = SyndicationFeed.Load(xmlReader);
        if (syndicationFeed is null)
        {
            return [];
        }

        var now = DateTimeOffset.UtcNow;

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

                var summary = item.Summary?.Text;
                if (!string.IsNullOrWhiteSpace(summary))
                {
                    summary = Regex
                        .Replace(summary, "<[^>]+>", " ")
                        .Trim();
                    if (summary.Length > 400)
                    {
                        summary = summary[..397] + "...";
                    }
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

    private static string? ExtractImageUrl(SyndicationItem item)
    {
        foreach (var link in item.Links)
        {
            if (link.Uri is null)
            {
                continue;
            }

            var mediaType = link.MediaType ?? string.Empty;
            if (mediaType.StartsWith("image/", StringComparison.OrdinalIgnoreCase))
            {
                return link.Uri.ToString();
            }

            if (string.Equals(link.RelationshipType, "enclosure", StringComparison.OrdinalIgnoreCase)
                && LooksLikeImageUrl(link.Uri.ToString()))
            {
                return link.Uri.ToString();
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

                if (IsMediaImageElement(element))
                {
                    var url = element.Attribute("url")?.Value;
                    if (!string.IsNullOrWhiteSpace(url) && Uri.TryCreate(url, UriKind.Absolute, out _))
                    {
                        return url.Trim();
                    }
                }

                var nested = element
                    .Descendants()
                    .FirstOrDefault(IsMediaImageElement);
                var nestedUrl = nested?.Attribute("url")?.Value;
                if (!string.IsNullOrWhiteSpace(nestedUrl)
                    && Uri.TryCreate(nestedUrl, UriKind.Absolute, out _))
                {
                    return nestedUrl.Trim();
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
                var src = match.Groups["src"].Value.Trim();
                if (Uri.TryCreate(src, UriKind.Absolute, out _) && LooksLikeImageUrl(src))
                {
                    return src;
                }
            }
        }

        return null;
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
