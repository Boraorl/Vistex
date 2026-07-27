using Vistex.Infrastructure.News;

namespace Vistex.UnitTests.News;

public sealed class NewsCoverageBuilderTests
{
    [Fact]
    public void Build_counts_unique_sources_excluding_primary()
    {
        var published = DateTimeOffset.Parse("2026-07-27T12:00:00Z", System.Globalization.CultureInfo.InvariantCulture);
        var (count, also) = NewsCoverageBuilder.Build(
            "Reuters",
            [
                ("CNBC", "https://www.cnbc.com/a", published),
                ("Yahoo Finance", "https://finance.yahoo.com/a", published.AddMinutes(1)),
                ("Reuters", "https://www.reuters.com/a", published.AddMinutes(2)),
                ("CNBC", "https://www.cnbc.com/b", published.AddMinutes(3)),
                ("BBC Business", "https://www.bbc.co.uk/a", published.AddMinutes(4)),
            ]);

        Assert.Equal(4, count);
        Assert.Equal(3, also.Count);
        Assert.Equal(["CNBC", "Yahoo Finance", "BBC Business"], also.Select(a => a.Source).ToArray());
    }

    [Fact]
    public void Build_skips_image_urls()
    {
        var published = DateTimeOffset.UtcNow;
        var (count, also) = NewsCoverageBuilder.Build(
            "CoinDesk",
            [
                ("Decrypt", "https://cdn.example.com/news.jpg", published),
                ("The Block", "https://www.theblock.co/story", published),
            ]);

        Assert.Equal(2, count);
        Assert.Single(also);
        Assert.Equal("The Block", also[0].Source);
    }
}
