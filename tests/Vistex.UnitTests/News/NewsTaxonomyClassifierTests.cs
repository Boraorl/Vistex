using Vistex.Domain.News;
using Vistex.Infrastructure.News;

namespace Vistex.UnitTests.News;

public sealed class NewsTaxonomyClassifierTests
{
    [Fact]
    public void Classify_fed_headline_as_macro_high_with_confidence()
    {
        var result = NewsTaxonomyClassifier.Classify(
            "Fed signals rate cut as CPI cools",
            "Central bank commentary after inflation data",
            "Reuters",
            sourceCount: 3,
            linkedSymbols: [],
            coveringSources: ["Bloomberg", "CNBC"]);

        Assert.Equal(NewsCategories.Macro, result.Category);
        Assert.Equal(NewsImportanceLevels.High, result.Importance);
        Assert.True(result.CategoryConfidence >= 0.5m);
        Assert.True(result.ImportanceConfidence >= 0.5m);
        Assert.Equal(1.00m, result.SourceReliability);
    }

    [Fact]
    public void Classify_bitcoin_as_crypto_positive()
    {
        var result = NewsTaxonomyClassifier.Classify(
            "Bitcoin surges past key resistance",
            null,
            "CoinDesk",
            sourceCount: 1,
            linkedSymbols: ["BTCUSD"]);

        Assert.Equal(NewsCategories.Crypto, result.Category);
        Assert.Equal(NewsSentiments.Positive, result.Sentiment);
        Assert.True(result.SentimentConfidence >= 0.55m);
        Assert.Equal(0.80m, result.SourceReliability);
    }

    [Fact]
    public void Classify_earnings_miss_as_negative_equity()
    {
        var result = NewsTaxonomyClassifier.Classify(
            "Apple misses earnings expectations",
            "Shares plunge after guidance cut",
            "CNBC",
            sourceCount: 2,
            linkedSymbols: ["AAPL"],
            coveringSources: ["Yahoo Finance"]);

        Assert.Equal(NewsCategories.Equity, result.Category);
        Assert.Equal(NewsSentiments.Negative, result.Sentiment);
        Assert.Equal(NewsImportanceLevels.Medium, result.Importance);
        Assert.Equal(0.85m, result.SourceReliability);
    }

    [Fact]
    public void Classify_neutral_when_no_lexicon_hits()
    {
        var result = NewsTaxonomyClassifier.Classify(
            "Company schedules quarterly presentation",
            "Details to follow next week",
            "MarketWatch",
            sourceCount: 1,
            linkedSymbols: []);

        Assert.Equal(NewsSentiments.Neutral, result.Sentiment);
        Assert.Equal(NewsImportanceLevels.Low, result.Importance);
        Assert.Equal(0.50m, result.SentimentConfidence);
        Assert.Equal(0.80m, result.SourceReliability);
    }

    [Fact]
    public void Classify_unknown_source_uses_default_reliability()
    {
        var result = NewsTaxonomyClassifier.Classify(
            "Obscure blog notes market chatter",
            null,
            "Random RSS",
            sourceCount: 1,
            linkedSymbols: []);

        Assert.Equal(NewsSourceReliabilityCatalog.DefaultReliability, result.SourceReliability);
    }
}

public sealed class NewsSourceReliabilityCatalogTests
{
    [Fact]
    public void MaxFor_uses_highest_covering_source()
    {
        var max = NewsSourceReliabilityCatalog.MaxFor(["CoinDesk", "Reuters", "Decrypt"]);
        Assert.Equal(1.00m, max);
    }
}
