namespace Vistex.Infrastructure.News;

public sealed record RssFeedDefinition(string Source, string Url);

public static class RssFeedCatalog
{
    public static IReadOnlyList<RssFeedDefinition> All { get; } =
    [
        new("WSJ Markets", "https://feeds.a.dj.com/rss/RSSMarketsMain.xml"),
        new("Yahoo Finance", "https://finance.yahoo.com/news/rssindex"),
        new("CNBC", "https://www.cnbc.com/id/10001147/device/rss/rss.html"),
        // Investing.com RSS is headline-only and their article pages return 403 to scrapers,
        // which produced empty in-app detail views. Prefer sources with usable summaries/body.
        new("MarketWatch", "https://www.marketwatch.com/rss/topstories"),
        new("Benzinga", "https://www.benzinga.com/feed"),
        new("Fortune", "https://fortune.com/feed/"),
        new("OilPrice", "https://oilprice.com/rss/main"),
        new("CoinDesk", "https://www.coindesk.com/arc/outboundfeeds/rss/"),
        new("Guardian Business", "https://www.theguardian.com/uk/business/rss"),
        new("BBC Business", "https://feeds.bbci.co.uk/news/business/rss.xml"),
        new("The Block", "https://www.theblock.co/rss.xml"),
        new("Decrypt", "https://decrypt.co/feed"),
        new("Cointelegraph", "https://cointelegraph.com/rss"),
        new("CryptoSlate", "https://cryptoslate.com/feed/"),
        new("Bitcoin Magazine", "https://bitcoinmagazine.com/feed"),
        new("CNN Business", "http://rss.cnn.com/rss/money_latest.rss"),
        new("NPR Business", "https://feeds.npr.org/1006/rss.xml"),
        // Turkish / BIST-oriented — verified live RSS with usable summaries (Jul 2026).
        new("Anadolu Ajansı Ekonomi", "https://www.aa.com.tr/tr/rss/default?cat=ekonomi"),
        new("Dünya Gazetesi", "https://www.dunya.com/rss"),
        new("Doviz.com", "https://www.doviz.com/news/rss"),
    ];
}
