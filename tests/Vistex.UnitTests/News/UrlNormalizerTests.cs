using Vistex.Application.News.Deduplication;

namespace Vistex.UnitTests.News;

public class UrlNormalizerTests
{
    [Fact]
    public void Normalize_StripsWwwAndTrailingSlash()
    {
        var a = UrlNormalizer.Normalize("https://www.example.com/story/1/");
        var b = UrlNormalizer.Normalize("https://example.com/story/1");

        Assert.Equal(a, b);
    }

    [Fact]
    public void Normalize_StripsTrackingParams()
    {
        var a = UrlNormalizer.Normalize("https://example.com/story/1?utm_source=rss&mod=rss_markets_main");
        var b = UrlNormalizer.Normalize("https://example.com/story/1");

        Assert.Equal(a, b);
    }

    [Fact]
    public void Normalize_KeepsMeaningfulQueryParams()
    {
        var a = UrlNormalizer.Normalize("https://example.com/story?id=42");
        var b = UrlNormalizer.Normalize("https://example.com/story?id=43");

        Assert.NotEqual(a, b);
    }
}
