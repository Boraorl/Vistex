using Vistex.Infrastructure.News;

namespace Vistex.UnitTests.News;

public sealed class NewsPublisherPolicyTests
{
    [Theory]
    [InlineData("Investing.com", true)]
    [InlineData("investing.com", true)]
    [InlineData("Yahoo Finance", false)]
    [InlineData(null, false)]
    public void IsHiddenFromFeed_matches_investing(string? source, bool expected)
    {
        Assert.Equal(expected, NewsPublisherPolicy.IsHiddenFromFeed(source));
    }

    [Theory]
    [InlineData("https://www.investing.com/news/foo", true)]
    [InlineData("https://www.wsj.com/articles/foo", true)]
    [InlineData("https://www.coindesk.com/markets/foo", false)]
    [InlineData("https://www.theguardian.com/business/foo", false)]
    public void ShouldSkipFullTextFetch_for_blocked_hosts(string url, bool expected)
    {
        Assert.Equal(expected, NewsPublisherPolicy.ShouldSkipFullTextFetch(url));
    }

    [Fact]
    public void IsListableUrl_rejects_image_enclosures()
    {
        Assert.False(NewsPublisherPolicy.IsListableUrl(
            "https://i-invdn-com.investing.com/news/LYNXMPEM1R0FI_M.jpg"));
        Assert.True(NewsPublisherPolicy.IsListableUrl(
            "https://www.coindesk.com/markets/example"));
    }
}
