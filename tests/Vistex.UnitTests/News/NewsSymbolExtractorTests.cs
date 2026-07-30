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

    [Fact]
    public async Task ExtractAsync_matches_garanti_turkish_alias_to_garan()
    {
        var extractor = new NewsSymbolExtractor(new FakeCatalog());
        var hits = await extractor.ExtractAsync(
            "Garanti BBVA ikinci çeyrekte 30,4 milyar TL net kâr açıkladı",
            null);

        Assert.Contains(hits, h => h.Symbol == "GARAN");
    }

    [Fact]
    public async Task ExtractAsync_does_not_tag_samsung_upbit_as_kchol_or_uniusd()
    {
        var extractor = new NewsSymbolExtractor(new FakeCatalog());
        var hits = await extractor.ExtractAsync(
            "Samsung unit explores stablecoin infrastructure with Upbit’s operator",
            "Samsung SDS is discussing stablecoin infrastructure and AI-based payment models with Dunamu, the operator of South Korean crypto exchange Upbit.");

        Assert.DoesNotContain(hits, h => h.Symbol == "KCHOL");
        Assert.DoesNotContain(hits, h => h.Symbol == "UNIUSD");
        Assert.Empty(hits);
    }

    [Fact]
    public async Task ExtractAsync_matches_koc_holding_phrase_to_kchol()
    {
        var extractor = new NewsSymbolExtractor(new FakeCatalog());
        var hits = await extractor.ExtractAsync(
            "Koç Holding ikinci çeyrek bilançosunu açıkladı",
            null);

        Assert.Contains(hits, h => h.Symbol == "KCHOL");
    }

    [Fact]
    public async Task ExtractAsync_matches_uniswap_not_unit()
    {
        var extractor = new NewsSymbolExtractor(new FakeCatalog());
        var uniHits = await extractor.ExtractAsync("Uniswap governance vote passes", null);
        var unitHits = await extractor.ExtractAsync("Samsung unit explores payments", null);

        Assert.Contains(uniHits, h => h.Symbol == "UNIUSD");
        Assert.DoesNotContain(unitHits, h => h.Symbol == "UNIUSD");
    }

    [Fact]
    public async Task ExtractAsync_does_not_tag_cash_flow_as_flowusd()
    {
        var extractor = new NewsSymbolExtractor(new FakeCatalog());
        var hits = await extractor.ExtractAsync(
            "The Big Cash Flow Problem That Is Sinking Meta Stock",
            null);

        Assert.Contains(hits, h => h.Symbol == "META");
        Assert.DoesNotContain(hits, h => h.Symbol == "FLOWUSD");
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
                new("GARAN", "Garanti BBVA", ["garanti", "garanti bbva", "garanti bankası"]),
                new("KCHOL", "Koc Holding", ["koç holding", "koc holding", "koç"]),
                new("UNIUSD", "Uniswap", ["uniswap", "uni"]),
                new("META", "Meta Platforms", ["meta", "facebook", "instagram"]),
                new("FLOWUSD", "Flow", ["flow"]),
            ]);
    }
}
