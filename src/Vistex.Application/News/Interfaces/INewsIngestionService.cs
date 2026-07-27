namespace Vistex.Application.News.Interfaces;

public interface INewsIngestionService
{
    Task<NewsIngestionResult> IngestAsync(CancellationToken cancellationToken = default);
}

public sealed record NewsIngestionResult(
    int ArticlesPersisted,
    int DuplicatesDetected,
    IReadOnlyList<string> ProviderErrors);
