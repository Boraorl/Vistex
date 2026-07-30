namespace Vistex.Application.News.Filtering;

/// <summary>
/// Keeps Turkish mixed feeds (AA / Dünya / Doviz) finance-relevant.
/// Off-topic general news (disease outbreaks, sports, celebrity, etc.) is dropped at ingest.
/// English market feeds are left alone.
/// </summary>
public static class TurkishFinanceNewsFilter
{
    private static readonly HashSet<string> FilteredSources = new(StringComparer.OrdinalIgnoreCase)
    {
        "Anadolu Ajansı Ekonomi",
        "Dünya Gazetesi",
        "Doviz.com",
    };

    // Hard reject — even if a weak finance word appears nearby.
    private static readonly string[] DropKeywords =
    [
        "ebola", "kolera", "kızamık", "kizamik", "salgın hastalık", "salgin hastalik",
        "futbol", "basketbol", "süper lig", "super lig", "maç sonucu", "mac sonucu",
        "magazin", "ünlü", "unlu", "dizi ", "sinema", "konser",
        "cinayet", "trafik kazası", "trafik kazasi", "yangın çıktı", "yangin cikti",
        "hava durumu", "burç ", "burc ",
        // Diplomacy / defense noise that sometimes carries the word "ekonomi"
        "msb", "milli savunma", "dışişleri", "disisleri", "nato zirve",
    ];

    // Allowlist — at least one finance/markets signal required for filtered sources.
    private static readonly string[] KeepKeywords =
    [
        // Markets / equities
        "borsa", "bist", "hisse", "endeks", "ipo", "halka arz", "spk", "takasbank",
        "bilanço", "bilanco", "net kâr", "net kar", "karşılık", "temettü", "temettu",
        "getiri", "yatırım", "yatirim", "portföy", "portfoy", "fon ", "etf",
        "garanti", "akbank", "işbank", "isbank", "yapı kredi", "yapi kredi", "halkbank",
        "vakıfbank", "vakifbank", "thy", "tüpraş", "tupras", "aselsan", "koç holding", "koc holding",
        "sabancı", "sabanci", "erdemir", "petkim", "bim ", "arçelik", "arcelik", "turkcell",
        // Macro / FX / rates
        "ekonomi", "enflasyon", "tüfe", "tufe", "üfe", "ufe", "faiz", "tcmb", "merkez bankası",
        "merkez bankasi", "tüik", "tuik", "bütçe", "butce", "cari açık", "cari acik",
        "gsyh", "büyüme", "buyume", "işsizlik", "issizlik", "istihdam",
        "döviz", "doviz", "kur ", "dolar", "euro", "avro", "sterlin", "swap", "tahvil", "bono",
        "usd", "eur", "try", "fed", "ecb", "fomc", "imf",
        // Commodities / energy / trade
        "petrol", "brent", "wti", "altın", "altin", "gümüş", "gumus", "emtia", "doğalgaz", "dogalgaz",
        "ihracat", "ithalat", "dış ticaret", "dis ticaret", "sanayi üretimi", "sanayi uretimi",
        "enerji", "akaryakıt", "akaryakit", "benzin", "motorin",
        // Banking / corporate finance
        "banka", "kredi", "mevduat", "sermaye", "şirket", "sirket", "holding", "finans",
        "reel sektör", "reel sektor", "üretim", "uretim", "fabrika", "yatırımcı", "yatirimci",
        "msci", "rating", "not artırımı", "not artirimi", "iflas", "konkordato",
        "kripto", "bitcoin", "ethereum", "blockchain",
    ];

    public static bool RequiresFilter(string? source)
        => !string.IsNullOrWhiteSpace(source) && FilteredSources.Contains(source.Trim());

    public static bool ShouldIngest(string source, string title, string? summary)
    {
        if (!RequiresFilter(source))
        {
            return true;
        }

        var text = $"{title} {summary}".ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        foreach (var drop in DropKeywords)
        {
            if (text.Contains(drop, StringComparison.Ordinal))
            {
                return false;
            }
        }

        foreach (var keep in KeepKeywords)
        {
            if (text.Contains(keep, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }
}
