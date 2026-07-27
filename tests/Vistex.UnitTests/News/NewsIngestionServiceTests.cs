using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Vistex.Application.Common;
using Vistex.Application.News.Interfaces;
using Vistex.Application.News.Models;
using Vistex.Application.News.Options;
using Vistex.Application.News.Services;
using Vistex.Domain.News;

namespace Vistex.UnitTests.News;

public class NewsIngestionServiceTests
{
    [Fact]
    public async Task IngestAsync_LinksSimilarHeadline_AsDuplicate()
    {
        var providerA = new FakeNewsSourceProvider(
            "source-a",
            [new RawNewsItem("Fed Holds Rates Steady Amid Inflation Concerns", "https://a.example.com/story-1", "Source A", DateTimeOffset.UtcNow)]);

        var providerB = new FakeNewsSourceProvider(
            "source-b",
            [new RawNewsItem("Federal Reserve Holds Rates Steady on Inflation Worries", "https://b.example.com/story-1", "Source B", DateTimeOffset.UtcNow)]);

        var store = new FakeNewsArticleStore();
        var options = Options.Create(new NewsOptions { DuplicateTitleThreshold = 0.4 });
        var service = new NewsIngestionService(
            [providerA, providerB],
            store,
            new NullNewsUpdateNotifier(),
            new NoOpSymbolEnrichment(),
            options,
            NullLogger<NewsIngestionService>.Instance);

        var result = await service.IngestAsync();

        Assert.Equal(2, result.ArticlesPersisted);
        Assert.Equal(1, result.DuplicatesDetected);
        Assert.Equal(2, store.SavedArticles.Count);
        Assert.Single(store.SavedArticles, a => a.DuplicateOfId != null);
    }

    [Fact]
    public async Task IngestAsync_SkipsUrlAlreadyPersistedInPreviousCycle()
    {
        var provider = new FakeNewsSourceProvider(
            "source-a",
            [new RawNewsItem("Already Seen Story", "https://a.example.com/seen", "Source A", DateTimeOffset.UtcNow)]);

        var store = new FakeNewsArticleStore(alreadySeenUrls: ["a.example.com/seen"]);
        var options = Options.Create(new NewsOptions());
        var service = new NewsIngestionService(
            [provider],
            store,
            new NullNewsUpdateNotifier(),
            new NoOpSymbolEnrichment(),
            options,
            NullLogger<NewsIngestionService>.Instance);

        var result = await service.IngestAsync();

        Assert.Equal(0, result.ArticlesPersisted);
    }

    [Fact]
    public async Task IngestAsync_RecordsProviderError_ButContinuesWithOtherProviders()
    {
        var failingProvider = new ThrowingNewsSourceProvider("broken-feed");
        var workingProvider = new FakeNewsSourceProvider(
            "source-a",
            [new RawNewsItem("A Real Headline", "https://a.example.com/story-2", "Source A", DateTimeOffset.UtcNow)]);

        var store = new FakeNewsArticleStore();
        var options = Options.Create(new NewsOptions());
        var service = new NewsIngestionService(
            [failingProvider, workingProvider],
            store,
            new NullNewsUpdateNotifier(),
            new NoOpSymbolEnrichment(),
            options,
            NullLogger<NewsIngestionService>.Instance);

        var result = await service.IngestAsync();

        Assert.Equal(1, result.ArticlesPersisted);
        Assert.Single(result.ProviderErrors);
        Assert.Contains("broken-feed", result.ProviderErrors[0]);
    }

    private sealed class FakeNewsSourceProvider(string name, IReadOnlyList<RawNewsItem> items) : INewsSourceProvider
    {
        public string Name => name;

        public Task<IReadOnlyList<RawNewsItem>> FetchAsync(CancellationToken cancellationToken = default)
            => Task.FromResult(items);
    }

    private sealed class ThrowingNewsSourceProvider(string name) : INewsSourceProvider
    {
        public string Name => name;

        public Task<IReadOnlyList<RawNewsItem>> FetchAsync(CancellationToken cancellationToken = default)
            => throw new InvalidOperationException("feed unreachable");
    }

    private sealed class FakeNewsArticleStore(IReadOnlyList<string>? alreadySeenUrls = null) : INewsArticleStore
    {
        private readonly HashSet<string> _seen = new(alreadySeenUrls ?? [], StringComparer.Ordinal);
        public List<NewsArticle> SavedArticles { get; } = [];

        public Task<IReadOnlyList<NewsArticle>> GetRecentCanonicalAsync(
            TimeSpan window,
            CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<NewsArticle>>(
                SavedArticles.Where(a => a.DuplicateOfId == null).ToList());

        public Task<bool> ExistsByNormalizedUrlAsync(
            string normalizedUrl,
            CancellationToken cancellationToken = default)
            => Task.FromResult(_seen.Contains(normalizedUrl));

        public Task<NewsArticle?> GetTrackedByNormalizedUrlAsync(
            string normalizedUrl,
            CancellationToken cancellationToken = default)
            => Task.FromResult(SavedArticles.FirstOrDefault(a => a.NormalizedUrl == normalizedUrl));

        public Task AddRangeAsync(
            IReadOnlyList<NewsArticle> articles,
            CancellationToken cancellationToken = default)
        {
            SavedArticles.AddRange(articles);
            foreach (var article in articles)
            {
                _seen.Add(article.NormalizedUrl);
            }

            return Task.CompletedTask;
        }

        public Task<NewsArticle?> GetTrackedByIdAsync(
            Guid id,
            CancellationToken cancellationToken = default)
            => Task.FromResult(SavedArticles.FirstOrDefault(a => a.Id == id));

        public Task SaveChangesAsync(CancellationToken cancellationToken = default)
            => Task.CompletedTask;
    }

    private sealed class NoOpSymbolEnrichment : INewsSymbolEnrichmentService
    {
        public Task EnrichArticlesAsync(
            IReadOnlyList<Guid> articleIds,
            CancellationToken cancellationToken = default)
            => Task.CompletedTask;

        public Task EnrichPendingAsync(
            int take = 80,
            CancellationToken cancellationToken = default)
            => Task.CompletedTask;
    }
}
