import type { NewsArticle, Quote } from "@/lib/types";

const STOP_WORDS = new Set([
  "inc",
  "corp",
  "ltd",
  "plc",
  "the",
  "and",
  "for",
  "with",
  "from",
  "holding",
  "group",
  "company",
  "limited",
  "shares",
  "stock",
  "token",
  "coin",
  "usd",
  "eur",
  "try",
  "usdt",
]);

/** Common headline aliases the ticker symbol alone won't catch. */
const ALIASES: Record<string, string[]> = {
  BTCUSD: ["bitcoin", "btc", "btc etf"],
  ETHUSD: ["ethereum", "ether", "eth"],
  SOLUSD: ["solana", "sol"],
  XRPUSD: ["xrp", "ripple"],
  DOGEUSD: ["dogecoin", "doge"],
  ADAUSD: ["cardano", "ada"],
  AVAXUSD: ["avalanche", "avax"],
  BNBUSD: ["binance", "bnb"],
  DOTUSD: ["polkadot", "dot"],
  LINKUSD: ["chainlink", "link"],
  MATICUSD: ["polygon", "matic"],
  AAPL: ["apple", "iphone", "tim cook"],
  MSFT: ["microsoft", "azure", "openai"],
  NVDA: ["nvidia", "gpu", "jensen huang"],
  TSLA: ["tesla", "elon musk", "musk"],
  AMZN: ["amazon", "aws", "bezos"],
  GOOGL: ["google", "alphabet", "youtube"],
  GOOG: ["google", "alphabet"],
  META: ["meta", "facebook", "instagram", "zuckerberg"],
  NFLX: ["netflix"],
  AMD: ["amd", "advanced micro"],
  INTC: ["intel"],
  MU: ["micron"],
  THYAO: ["thy", "turkish airlines"],
  GARAN: ["garanti", "garanti bbva"],
  AKBNK: ["akbank"],
  ISCTR: ["isbank", "işbank", "is bank"],
  EREGL: ["erdemir"],
  ASELS: ["aselsan"],
  BIMAS: ["bim"],
  KCHOL: ["koc holding", "koç"],
  USDTRY: ["usd/try", "dollar", "greenback", "fed"],
  EURTRY: ["euro", "ecb", "eur/try"],
  GBPTRY: ["sterling", "pound", "gbp"],
  XAUUSD: ["gold", "bullion", "xau"],
  XAGUSD: ["silver", "xag"],
  BRENTUSD: ["brent", "crude", "oil"],
  WTIUSD: ["wti", "crude", "oil"],
  GOLD: ["gold", "bullion"],
  SILVER: ["silver"],
};

const CLASS_KEYWORDS: Record<string, string[]> = {
  crypto: ["bitcoin", "ethereum", "crypto", "cryptocurrency", "token", "blockchain", "etf", "btc", "eth"],
  equity: ["stock", "shares", "nasdaq", "s&p", "wall street", "earnings", "equity", "dow"],
  bist: ["bist", "borsa", "istanbul", "turkey", "turkish", "lira", "türkiye"],
  forex: ["forex", "currency", "dollar", "euro", "yen", "sterling", "fx ", "exchange rate", "central bank"],
  commodity: ["oil", "gold", "silver", "crude", "brent", "wti", "commodity", "copper", "wheat"],
};

function normalize(text: string): string {
  return text.toLowerCase().replace(/[^a-z0-9\s./-]/g, " ");
}

function symbolVariants(symbol: string): string[] {
  const upper = symbol.toUpperCase();
  const lower = upper.toLowerCase();
  const variants = new Set<string>([lower]);

  for (const suffix of ["usdt", "usd", "eur", "try", "btc", "eth"]) {
    if (lower.endsWith(suffix) && lower.length > suffix.length + 1) {
      variants.add(lower.slice(0, -suffix.length));
    }
  }

  // Pair form: EURTRY → "eur/try", "eur try"
  if (upper.length === 6 && /^[A-Z]{6}$/.test(upper)) {
    const base = lower.slice(0, 3);
    const quote = lower.slice(3);
    variants.add(`${base}/${quote}`);
    variants.add(`${base} ${quote}`);
  }

  return [...variants];
}

function nameTokens(name: string): string[] {
  return normalize(name)
    .split(/[\s./-]+/)
    .map((w) => w.trim())
    .filter((w) => w.length >= 3 && !STOP_WORDS.has(w));
}

function haystack(article: NewsArticle): string {
  return normalize(`${article.title} ${article.summary ?? ""}`);
}

function scoreArticle(article: NewsArticle, needles: string[]): number {
  const text = haystack(article);
  let score = 0;
  for (const needle of needles) {
    if (!needle || needle.length < 2) {
      continue;
    }
    if (text.includes(needle)) {
      // Prefer title hits and longer / more specific needles.
      const inTitle = normalize(article.title).includes(needle);
      score += (inTitle ? 4 : 2) + Math.min(needle.length, 10) * 0.15;
    }
  }
  return score;
}

/**
 * Rank news for an asset detail page.
 * 1) Direct symbol / name / alias hits
 * 2) Soft fill from the same asset class so the section is rarely empty
 *    (RSS feeds rarely mention every BIST/FX ticker by code).
 */
export function findRelatedNews(
  articles: NewsArticle[],
  quote: Quote,
  take = 5,
): NewsArticle[] {
  if (articles.length === 0) {
    return [];
  }

  const upper = quote.symbol.toUpperCase();
  const typeKey = quote.type.toLowerCase();
  const needles = [
    ...symbolVariants(quote.symbol),
    ...nameTokens(quote.name),
    ...(ALIASES[upper] ?? []),
  ];

  const uniqueNeedles = [...new Set(needles.map((n) => n.toLowerCase()))];

  const ranked = articles
    .map((article) => ({ article, score: scoreArticle(article, uniqueNeedles) }))
    .filter((row) => row.score > 0)
    .sort((a, b) => b.score - a.score);

  const picked: NewsArticle[] = [];
  const seen = new Set<string>();

  for (const row of ranked) {
    if (seen.has(row.article.id)) {
      continue;
    }
    seen.add(row.article.id);
    picked.push(row.article);
    if (picked.length >= take) {
      return picked;
    }
  }

  // Soft fallback: asset-class keywords keep the section useful when the ticker
  // itself never appears in English RSS headlines (common for BIST / FX pairs).
  const classNeedles = CLASS_KEYWORDS[typeKey] ?? [];
  if (classNeedles.length > 0 && picked.length < take) {
    const classRanked = articles
      .map((article) => ({ article, score: scoreArticle(article, classNeedles) }))
      .filter((row) => row.score > 0 && !seen.has(row.article.id))
      .sort((a, b) => b.score - a.score);

    for (const row of classRanked) {
      seen.add(row.article.id);
      picked.push(row.article);
      if (picked.length >= take) {
        break;
      }
    }
  }

  return picked;
}
