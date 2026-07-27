using Vistex.Application.News.Interfaces;
using Vistex.Application.News.Models;
using Vistex.Infrastructure.News;

namespace Vistex.UnitTests.News;

public sealed class NewsSymbolExtractorTests
{
    [Fact]
    public async Task ExtractAsync_matches_nvidia_alias_to_nvda()
    {
        var extractor = new NewsSymbolExtractor(new FakeCatalog());
        var hits = await extractor.ExtractAsync(
            "Nvidia earnings beat expectations on AI demand",
            null);

        Assert.Contains(hits, h => h.Symbol == "NVDA");
    }

    [Fact]
    public async Task ExtractAsync_matches_bitcoin_to_btcusd()
    {
        var extractor = new NewsSymbolExtractor(new FakeCatalog());
        var hits = await extractor.ExtractAsync(
            "Bitcoin ETFs shed $465M over two days",
            null);

        Assert.Contains(hits, h => h.Symbol == "BTCUSD");
    }

    private sealed class FakeCatalog : INewsSymbolCatalog
    {
        public Task<IReadOnlyList<SymbolCatalogEntry>> GetEntriesAsync(
            CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<SymbolCatalogEntry>>(
            [
                new("NVDA", "NVIDIA Corporation", ["nvidia", "jensen huang"]),
                new("BTCUSD", "Bitcoin", ["bitcoin", "btc", "btc etf"]),
                new("AAPL", "Apple Inc.", ["apple", "iphone"]),
            ]);
    }
}
