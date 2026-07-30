using Vistex.Application.News.Filtering;

namespace Vistex.UnitTests.News;

public sealed class TurkishFinanceNewsFilterTests
{
    [Theory]
    [InlineData("Anadolu Ajansı Ekonomi", "BM'den korkutan uyarı: Ebola şimdi de açlık krizini derinleştiriyor", null, false)]
    [InlineData("Dünya Gazetesi", "WestJet’te 72 saatlik grev sayacı başladı", null, false)]
    [InlineData("Dünya Gazetesi", "MSB'den Türkiye-Irak mesajı: Ekonomi ve enerji ön planda", null, false)]
    [InlineData("Anadolu Ajansı Ekonomi", "Garanti BBVA'dan 2026'nın ilk yarısında 64,4 milyar TL net kâr", null, true)]
    [InlineData("Doviz.com", "Türkiye’nin ekonomide ağustos ajandası netleşti", null, true)]
    [InlineData("Dünya Gazetesi", "SPK’dan MSCI hamlesi: Türkiye’nin gelişmekte olan piyasa statüsü", null, true)]
    [InlineData("Dünya Gazetesi", "Euro Bölgesi'nde işsizlik haziranda yüzde 6,3 oldu", null, true)]
    [InlineData("BBC Business", "Ebola outbreak spreads in region", null, true)] // non-TR source: unfiltered
    public void ShouldIngest_FiltersTurkishFeedsByFinanceRelevance(
        string source,
        string title,
        string? summary,
        bool expected)
    {
        Assert.Equal(expected, TurkishFinanceNewsFilter.ShouldIngest(source, title, summary));
    }
}
