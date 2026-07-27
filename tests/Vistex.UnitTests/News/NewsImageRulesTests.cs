using Vistex.Infrastructure.News;

namespace Vistex.UnitTests.News;

public sealed class NewsImageRulesTests
{
    [Theory]
    [InlineData("https://i-invdn-com.investing.com/news/world_news_2_108x81.jpg")]
    [InlineData("https://cdn.example.com/images/placeholder-news.png")]
    [InlineData("https://cdn.example.com/news/no_image.jpg")]
    [InlineData("not-a-url")]
    [InlineData(null)]
    [InlineData("")]
    public void Sanitize_drops_placeholder_and_invalid_urls(string? url)
    {
        Assert.Null(NewsImageRules.Sanitize(url));
    }

    [Fact]
    public void Sanitize_keeps_real_article_images()
    {
        var url = "https://cdn.sanity.io/images/s3y3vcno/production/80da2f00868990a0c7d6b1977ab9e547140f89a4-1920x1080.jpg";
        Assert.Equal(url, NewsImageRules.Sanitize(url));
    }
}
