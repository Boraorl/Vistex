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
    private const string CacheKey = "news-symbol-catalog-v2";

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
        ["DOTUSD"] = ["polkadot", "dot"],
        ["LINKUSD"] = ["chainlink", "link"],
        ["MATICUSD"] = ["polygon", "matic"],
        ["TRXUSD"] = ["tron", "trx"],
        ["TONUSD"] = ["toncoin", "ton"],
        ["NEARUSD"] = ["near protocol", "near"],
        ["UNIUSD"] = ["uniswap", "uni"],
        ["LTCUSD"] = ["litecoin", "ltc"],
        ["ATOMUSD"] = ["cosmos", "atom"],
        ["APTUSD"] = ["aptos", "apt"],
        ["SUIUSD"] = ["sui"],
        ["SHIBUSD"] = ["shiba", "shib"],
        ["PEPEUSD"] = ["pepe"],
        ["AAVEUSD"] = ["aave"],
        ["MKRUSD"] = ["maker", "mkr", "makerdao"],
        ["XLMUSD"] = ["stellar", "xlm"],
        ["HBARUSD"] = ["hedera", "hbar"],
        ["ARBUSD"] = ["arbitrum", "arb"],
        ["OPUSD"] = ["optimism"],
        ["RENDERUSD"] = ["render", "rndr"],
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
        ["THYAO"] = ["thy", "turkish airlines"],
        ["GARAN"] = ["garanti", "garanti bbva"],
        ["AKBNK"] = ["akbank"],
        ["ISCTR"] = ["isbank", "is bank"],
        ["EREGL"] = ["erdemir"],
        ["ASELS"] = ["aselsan"],
        ["BIMAS"] = ["bim"],
        ["KCHOL"] = ["koc holding"],
        ["USDTRY"] = ["usd/try", "usd try", "us dollar", "greenback", "fed", "fomc", "dollar"],
        ["EURTRY"] = ["eur/try", "eur try", "euro", "ecb"],
        ["GBPTRY"] = ["gbp/try", "gbp try", "sterling", "pound", "boe", "bank of england"],
        ["JPYTRY"] = ["jpy/try", "jpy try", "yen", "boj", "bank of japan"],
        ["CHFTRY"] = ["chf/try", "swiss franc", "snb"],
        ["AUDTRY"] = ["aud/try", "aussie", "rba", "australian dollar"],
        ["CADTRY"] = ["cad/try", "loonie", "canadian dollar", "boc"],
        ["CNYTRY"] = ["cny/try", "yuan", "renminbi", "pboc"],
        ["XAUUSD"] = ["gold", "bullion", "xau"],
        ["XAGUSD"] = ["silver", "xag"],
        ["BRENTUSD"] = ["brent", "crude oil", "brent crude"],
        ["WTIUSD"] = ["wti", "wti crude", "crude"],
        ["NGUSD"] = ["natural gas", "natgas"],
        ["HGUSD"] = ["copper"],
        ["WHEATUSD"] = ["wheat"],
        ["CORNUSD"] = ["corn"],
        ["COFFEEUSD"] = ["coffee"],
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

        // Crypto BTCUSD → btc, bitcoin (name already matched separately)
        if (type.Contains("crypto", StringComparison.Ordinal)
            && upper.EndsWith("USD", StringComparison.Ordinal)
            && upper.Length > 3)
        {
            var baseCode = upper[..^3].ToLowerInvariant();
            if (baseCode.Length >= 3)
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

        // Commodity bases
        if (type.Contains("commodity", StringComparison.Ordinal)
            && upper.EndsWith("USD", StringComparison.Ordinal)
            && upper.Length > 3)
        {
            var baseCode = upper[..^3].ToLowerInvariant();
            if (baseCode.Length >= 3)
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
