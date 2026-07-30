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

    [Fact]
    public void Sanitize_upgrades_dunya_tiny_thumb_to_large_cdn_variant()
    {
        var tiny =
            "https://image.dunya.com/rcman/Cw160h90q95gc/storage/files/images/2026/07/30/westjet-aafa_cover.jpg";
        var expected =
            "https://image.dunya.com/rcman/Cw1280h720q95gc/storage/files/images/2026/07/30/westjet-aafa_cover.jpg";

        Assert.Equal(expected, NewsImageRules.Sanitize(tiny));
    }

    [Fact]
    public void Sanitize_keeps_aa_cdn_image()
    {
        var url =
            "https://cdnuploads.aa.com.tr/uploads/Contents/2026/07/30/thumbs_b_c_83036ffc8d1c83f85d3ad18aeff8e05c.jpg";
        Assert.Equal(url, NewsImageRules.Sanitize(url));
    }
}
