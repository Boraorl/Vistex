using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Vistex.Application.News.Interfaces;
using Vistex.Application.News.Models;
using Vistex.Infrastructure.Persistence;

namespace Vistex.Infrastructure.News;

public sealed class NewsSymbolCatalog(
    VistexDbContext dbContext,
    IMemoryCache memoryCache) : INewsSymbolCatalog
{
    private const string CacheKey = "news-symbol-catalog-v5";

    /// <summary>
    /// Crypto base codes that are also common English words — never auto-alias.
    /// </summary>
    private static readonly HashSet<string> AmbiguousCryptoBases = new(StringComparer.OrdinalIgnoreCase)
    {
        "flow", "render", "near", "link", "atom", "move", "beam", "one", "ton", "dot", "uni", "apt",
    };

    /// <summary>
    /// Crypto base codes (3 letters) safe to auto-match as whole words.
    /// </summary>
    private static readonly HashSet<string> SafeShortCryptoBases = new(StringComparer.OrdinalIgnoreCase)
    {
        "btc", "eth", "xrp", "bnb", "trx", "ltc", "xlm", "sol", "ada", "avax",
        "doge", "matic", "shib", "aave", "mkr", "hbar", "inj", "sui", "tao",
        "wif", "pepe", "bonk", "rndr",
    };

    /// <summary>Hand-tuned aliases (equity majors + crypto + FX + commodities).</summary>
    private static readonly Dictionary<string, string[]> StaticAliases = new(StringComparer.OrdinalIgnoreCase)
    {
        ["BTCUSD"] = ["bitcoin", "btc", "btc etf", "satoshi"],
        ["ETHUSD"] = ["ethereum", "ether", "eth", "eth etf"],
        ["SOLUSD"] = ["solana", "sol"],
        ["XRPUSD"] = ["xrp", "ripple"],
        ["DOGEUSD"] = ["dogecoin", "doge"],
        ["ADAUSD"] = ["cardano", "ada"],
        ["AVAXUSD"] = ["avalanche", "avax"],
        ["BNBUSD"] = ["binance", "bnb", "bnb chain"],
        ["DOTUSD"] = ["polkadot"],
        ["LINKUSD"] = ["chainlink"],
        ["MATICUSD"] = ["polygon", "matic"],
        ["TRXUSD"] = ["tron", "trx"],
        ["TONUSD"] = ["toncoin"],
        ["NEARUSD"] = ["near protocol"],
        ["UNIUSD"] = ["uniswap"],
        ["LTCUSD"] = ["litecoin", "ltc"],
        ["ATOMUSD"] = ["cosmos"],
        ["APTUSD"] = ["aptos"],
        ["SUIUSD"] = ["sui"],
        ["SHIBUSD"] = ["shiba", "shib"],
        ["PEPEUSD"] = ["pepe"],
        ["AAVEUSD"] = ["aave"],
        ["MKRUSD"] = ["makerdao", "mkr"],
        ["XLMUSD"] = ["stellar", "xlm"],
        ["HBARUSD"] = ["hedera", "hbar"],
        ["ARBUSD"] = ["arbitrum"],
        ["OPUSD"] = ["optimism"],
        ["RENDERUSD"] = ["render network", "rndr"],
        ["INJUSD"] = ["injective", "inj"],
        ["TAOUSD"] = ["bittensor", "tao"],
        ["WIFUSD"] = ["dogwifhat", "wif"],
        ["BONKUSD"] = ["bonk"],
        ["AAPL"] = ["apple", "iphone", "tim cook"],
        ["MSFT"] = ["microsoft", "azure", "openai"],
        ["NVDA"] = ["nvidia", "jensen huang"],
        ["TSLA"] = ["tesla", "elon musk"],
        ["AMZN"] = ["amazon", "aws", "bezos"],
        ["GOOGL"] = ["google", "alphabet", "youtube"],
        ["GOOG"] = ["google", "alphabet"],
        ["META"] = ["meta", "facebook", "instagram", "zuckerberg"],
        ["NFLX"] = ["netflix"],
        ["AMD"] = ["amd", "advanced micro"],
        ["INTC"] = ["intel"],
        ["MU"] = ["micron"],
        ["THYAO"] = ["thy", "turkish airlines", "türk hava yolları", "turk hava yollari"],
        ["GARAN"] = ["garanti", "garanti bbva", "garanti bankası", "garanti bankasi"],
        ["AKBNK"] = ["akbank"],
        ["ISCTR"] = ["isbank", "işbank", "is bank", "iş bankası", "is bankasi", "Türkiye İş Bankası"],
        ["YKBNK"] = ["yapı kredi", "yapi kredi", "yapikredi"],
        ["VAKBN"] = ["vakıfbank", "vakifbank", "vakıf bank"],
        ["HALKB"] = ["halkbank", "halk bankası"],
        ["EREGL"] = ["erdemir", "ereğli demir"],
        // Bare "koç"/"koc" is too loose (and "koç"→"ko" used to substring-hit "Korean").
        ["KCHOL"] = ["koç holding", "koc holding"],
        ["SAHOL"] = ["sabancı holding", "sabanci holding", "sabancı", "sabanci"],
        ["BIMAS"] = ["bim", "bım"],
        ["TUPRS"] = ["tüpraş", "tupras"],
        ["ASELS"] = ["aselsan"],
        ["TCELL"] = ["turkcell", "türkcell"],
        ["SISE"] = ["şişecam", "sisecam"],
        ["FROTO"] = ["ford otosan", "otosan"],
        ["TOASO"] = ["tofaş", "tofas"],
        ["PGSUS"] = ["pegasus"],
        ["TAVHL"] = ["tav havalimanları", "tav airports", "tav air"],
        ["ARCLK"] = ["arçelik", "arcelik"],
        ["PETKM"] = ["petkim"],
        ["SASA"] = ["sasa polyester"],
        ["KOZAL"] = ["koza altın", "koza gold", "kozal"],
        ["ALARK"] = ["alarko"],
        ["ASTOR"] = ["astor enerji"],
        ["ENKAI"] = ["enka inşaat", "enka construction"],
        ["EKGYO"] = ["emlak konut", "ekgyo"],
        ["KRDMD"] = ["kardemir"],
        ["MGROS"] = ["migros"],
        ["ULKER"] = ["ülker", "ulker"],
        ["USDTRY"] = ["usd/try", "usd try", "us dollar", "greenback", "fed", "fomc", "dollar", "dolar", "tcmb", "merkez bankası"],
        ["EURTRY"] = ["eur/try", "eur try", "euro", "ecb", "avro"],
        ["GBPTRY"] = ["gbp/try", "gbp try", "sterling", "pound", "boe", "bank of england"],
        ["JPYTRY"] = ["jpy/try", "jpy try", "yen", "boj", "bank of japan"],
        ["CHFTRY"] = ["chf/try", "swiss franc", "snb"],
        ["AUDTRY"] = ["aud/try", "aussie", "rba", "australian dollar"],
        ["CADTRY"] = ["cad/try", "loonie", "canadian dollar", "boc"],
        ["CNYTRY"] = ["cny/try", "yuan", "renminbi", "pboc"],
        ["XAUUSD"] = ["gold", "bullion", "xau", "altın", "altin"],
        ["XAGUSD"] = ["silver", "xag", "gümüş", "gumus"],
        ["BRENTUSD"] = ["brent", "crude oil", "brent crude"],
        ["WTIUSD"] = ["wti", "wti crude"],
        ["NGUSD"] = ["natural gas", "natgas"],
        ["HGUSD"] = ["copper", "bakır", "bakir"],
        ["WHEATUSD"] = ["wheat", "buğday", "bugday"],
        ["CORNUSD"] = ["corn", "mısır", "misir"],
        ["COFFEEUSD"] = ["coffee", "kahve"],
    };

    private static readonly Dictionary<string, string[]> FxBaseAliases = new(StringComparer.OrdinalIgnoreCase)
    {
        ["USD"] = ["us dollar", "greenback", "fed", "fomc", "dollar"],
        ["EUR"] = ["euro", "ecb"],
        ["GBP"] = ["sterling", "pound", "boe", "bank of england"],
        ["JPY"] = ["yen", "boj", "bank of japan"],
        ["CHF"] = ["swiss franc", "snb"],
        ["AUD"] = ["aussie", "rba", "australian dollar"],
        ["CAD"] = ["loonie", "canadian dollar", "boc"],
        ["NZD"] = ["kiwi", "rbnz", "new zealand dollar"],
        ["CNY"] = ["yuan", "renminbi", "pboc"],
        ["SEK"] = ["krona", "riksbank"],
        ["NOK"] = ["norwegian krone", "norges bank"],
    };

    public async Task<IReadOnlyList<SymbolCatalogEntry>> GetEntriesAsync(
        CancellationToken cancellationToken = default)
    {
        if (memoryCache.TryGetValue(CacheKey, out IReadOnlyList<SymbolCatalogEntry>? cached)
            && cached is not null)
        {
            return cached;
        }

        var assets = await dbContext.Assets
            .AsNoTracking()
            .Where(a => a.IsActive)
            .Select(a => new { a.Symbol, a.Name, a.Type })
            .ToListAsync(cancellationToken);

        var bySymbol = new Dictionary<string, SymbolCatalogEntry>(StringComparer.OrdinalIgnoreCase);

        foreach (var asset in assets)
        {
            var aliases = CollectAliases(asset.Symbol, asset.Name, asset.Type.ToString());
            bySymbol[asset.Symbol] = new SymbolCatalogEntry(asset.Symbol, asset.Name, aliases);
        }

        // Ensure static majors exist even if not yet in Assets table.
        foreach (var (symbol, aliases) in StaticAliases)
        {
            if (bySymbol.ContainsKey(symbol))
            {
                continue;
            }

            bySymbol[symbol] = new SymbolCatalogEntry(symbol, symbol, aliases.ToList());
        }

        var entries = bySymbol.Values.ToList();
        memoryCache.Set(CacheKey, entries, TimeSpan.FromMinutes(10));
        return entries;
    }

    private static List<string> CollectAliases(string symbol, string name, string assetType)
    {
        var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        if (StaticAliases.TryGetValue(symbol, out var staticList))
        {
            foreach (var a in staticList)
            {
                set.Add(a);
            }
        }

        var upper = symbol.ToUpperInvariant();
        var type = assetType.ToLowerInvariant();

        // Crypto BTCUSD → btc (only safe short bases; never auto-add uni/near/link/flow…)
        if (type.Contains("crypto", StringComparison.Ordinal)
            && upper.EndsWith("USD", StringComparison.Ordinal)
            && upper.Length > 3)
        {
            var baseCode = upper[..^3].ToLowerInvariant();
            if (AmbiguousCryptoBases.Contains(baseCode))
            {
                // Prefer static multi-word aliases only.
            }
            else if (baseCode.Length >= 4 || SafeShortCryptoBases.Contains(baseCode))
            {
                set.Add(baseCode);
            }
        }

        // Forex USDTRY → dollar/fed aliases for the base currency
        if (type.Contains("forex", StringComparison.Ordinal)
            && upper.Length == 6
            && upper.All(char.IsLetter))
        {
            var baseCcy = upper[..3];
            var quoteCcy = upper[3..];
            set.Add($"{baseCcy}/{quoteCcy}".ToLowerInvariant());
            set.Add($"{baseCcy} {quoteCcy}".ToLowerInvariant());
            if (FxBaseAliases.TryGetValue(baseCcy, out var fxAliases))
            {
                foreach (var a in fxAliases)
                {
                    set.Add(a);
                }
            }
        }

        // Commodity bases (brent/wti/xau… — skip ultra-short / ambiguous)
        if (type.Contains("commodity", StringComparison.Ordinal)
            && upper.EndsWith("USD", StringComparison.Ordinal)
            && upper.Length > 3)
        {
            var baseCode = upper[..^3].ToLowerInvariant();
            if (baseCode.Length >= 4)
            {
                set.Add(baseCode);
            }
        }

        if (!string.IsNullOrWhiteSpace(name) && name.Length >= 4
            && !name.Equals(symbol, StringComparison.OrdinalIgnoreCase))
        {
            set.Add(name.Trim().ToLowerInvariant());
        }

        return set.Where(a => a.Length >= 3).ToList();
    }
}
