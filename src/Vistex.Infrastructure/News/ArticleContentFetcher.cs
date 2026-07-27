using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using AngleSharp;
using AngleSharp.Dom;
using AngleSharp.Html.Parser;
using Microsoft.Extensions.Logging;
using Vistex.Application.News.Interfaces;

namespace Vistex.Infrastructure.News;

public sealed class ArticleContentFetcher(
    HttpClient httpClient,
    ILogger<ArticleContentFetcher> logger) : IArticleContentFetcher
{
    private static readonly HashSet<string> ContentTags = new(StringComparer.OrdinalIgnoreCase)
    {
        "p", "h1", "h2", "h3", "h4", "blockquote", "ul", "ol", "li", "figure", "img", "pre", "code"
    };

    public async Task<FetchedArticleContent?> FetchAsync(
        string articleUrl,
        CancellationToken cancellationToken = default)
    {
        if (!Uri.TryCreate(articleUrl, UriKind.Absolute, out var uri)
            || uri.Scheme is not ("http" or "https"))
        {
            return null;
        }

        // Some feeds occasionally surface enclosure image URLs as the item link.
        if (LooksLikeImagePath(uri.AbsolutePath))
        {
            logger.LogDebug("Skipping non-HTML article URL {Url}", articleUrl);
            return null;
        }

        using var request = new HttpRequestMessage(HttpMethod.Get, uri);
        request.Headers.TryAddWithoutValidation(
            "Accept",
            "text/html,application/xhtml+xml,application/xml;q=0.9,*/*;q=0.8");
        request.Headers.TryAddWithoutValidation("Accept-Language", "en-US,en;q=0.9");

        using var response = await httpClient.SendAsync(request, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            logger.LogWarning("Article fetch failed {Status} for {Url}", (int)response.StatusCode, articleUrl);
            return null;
        }

        var html = await response.Content.ReadAsStringAsync(cancellationToken);
        if (string.IsNullOrWhiteSpace(html))
        {
            return null;
        }

        var parser = new HtmlParser();
        var document = await parser.ParseDocumentAsync(html, cancellationToken);

        var imageUrl = NewsImageRules.Sanitize(ExtractImage(document, uri));
        var articleRoot = FindArticleRoot(document);
        var contentHtml = Sanitize(articleRoot, uri);
        var summary = BuildSummary(articleRoot);

        if (string.IsNullOrWhiteSpace(contentHtml)
            && string.IsNullOrWhiteSpace(summary)
            && string.IsNullOrWhiteSpace(imageUrl))
        {
            return null;
        }

        return new FetchedArticleContent(contentHtml, imageUrl, summary);
    }

    private static bool LooksLikeImagePath(string path)
        => path.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase)
           || path.EndsWith(".jpeg", StringComparison.OrdinalIgnoreCase)
           || path.EndsWith(".png", StringComparison.OrdinalIgnoreCase)
           || path.EndsWith(".webp", StringComparison.OrdinalIgnoreCase)
           || path.EndsWith(".gif", StringComparison.OrdinalIgnoreCase)
           || path.EndsWith(".svg", StringComparison.OrdinalIgnoreCase);

    private static IElement? FindArticleRoot(IDocument document)
    {
        var candidates = new[]
        {
            document.QuerySelector("article"),
            document.QuerySelector("[role='main']"),
            document.QuerySelector("main"),
            document.QuerySelector(".article-body"),
            document.QuerySelector(".article__body"),
            document.QuerySelector(".story-body"),
            document.QuerySelector("#article-body"),
            document.Body
        };

        return candidates.FirstOrDefault(c => c is not null);
    }

    private static string? ExtractImage(IDocument document, Uri baseUri)
    {
        var og = document.QuerySelector("meta[property='og:image']")?.GetAttribute("content")
            ?? document.QuerySelector("meta[name='twitter:image']")?.GetAttribute("content");

        if (!string.IsNullOrWhiteSpace(og) && Uri.TryCreate(baseUri, og, out var absolute))
        {
            return absolute.ToString();
        }

        var img = document.QuerySelector("article img[src], main img[src], .article-body img[src]");
        var src = img?.GetAttribute("src");
        if (!string.IsNullOrWhiteSpace(src) && Uri.TryCreate(baseUri, src, out var imgUri))
        {
            return imgUri.ToString();
        }

        return null;
    }

    private static string? Sanitize(IElement? root, Uri baseUri)
    {
        if (root is null)
        {
            return null;
        }

        var builder = new StringBuilder();
        foreach (var node in root.QuerySelectorAll("p, h2, h3, h4, blockquote, li, img"))
        {
            if (node.LocalName.Equals("img", StringComparison.OrdinalIgnoreCase))
            {
                var src = node.GetAttribute("src");
                if (string.IsNullOrWhiteSpace(src))
                {
                    continue;
                }

                if (!Uri.TryCreate(baseUri, src, out var imgUri))
                {
                    continue;
                }

                var alt = WebUtility.HtmlEncode(node.GetAttribute("alt") ?? string.Empty);
                builder.Append("<p><img src=\"")
                    .Append(WebUtility.HtmlEncode(imgUri.ToString()))
                    .Append("\" alt=\"")
                    .Append(alt)
                    .Append("\" /></p>");
                continue;
            }

            var text = CollapseWhitespace(node.TextContent);
            if (text.Length < 40 && node.LocalName.Equals("p", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (string.IsNullOrWhiteSpace(text))
            {
                continue;
            }

            var tag = ContentTags.Contains(node.LocalName) ? node.LocalName.ToLowerInvariant() : "p";
            builder.Append('<').Append(tag).Append('>')
                .Append(WebUtility.HtmlEncode(text))
                .Append("</").Append(tag).Append('>');
        }

        var html = builder.ToString();
        return string.IsNullOrWhiteSpace(html) ? null : html;
    }

    private static string? BuildSummary(IElement? root)
    {
        if (root is null)
        {
            return null;
        }

        var first = root.QuerySelectorAll("p")
            .Select(p => CollapseWhitespace(p.TextContent))
            .FirstOrDefault(t => t.Length >= 60);

        if (first is null)
        {
            return null;
        }

        return first.Length <= 320 ? first : first[..317] + "...";
    }

    private static string CollapseWhitespace(string? value)
        => Regex.Replace(value ?? string.Empty, @"\s+", " ").Trim();
}
