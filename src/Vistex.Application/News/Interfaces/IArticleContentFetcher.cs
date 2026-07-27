namespace Vistex.Application.News.Interfaces;

public interface IArticleContentFetcher
{
    Task<FetchedArticleContent?> FetchAsync(
        string articleUrl,
        CancellationToken cancellationToken = default);
}

public sealed record FetchedArticleContent(
    string? ContentHtml,
    string? ImageUrl,
    string? Summary);
