import type {
  AssetIntelligence,
  AssetIntelligenceResponse,
  AssetProfile,
  AssetProfileResponse,
  BookRelatedEvent,
  BookRelatedEventsResponse,
  ChartData,
  ChartResponse,
  EconomicEvent,
  EconomicEventsResponse,
  NewsArticle,
  NewsArticleDetail,
  NewsDetailResponse,
  NewsProviderHealth,
  NewsResponse,
  PortfolioPerformance,
  PortfolioPerformanceResponse,
  PortfolioSummary,
  PortfolioSummaryResponse,
  PortfolioTransaction,
  PortfolioTransactionResponse,
  PortfolioTransactionsResponse,
  Quote,
  QuotesResponse,
  TransactionSide,
} from "./types";

const API_BASE =
  process.env.NEXT_PUBLIC_API_BASE_URL?.replace(/\/$/, "") ??
  "http://localhost:5080";

export function getApiBaseUrl(): string {
  return API_BASE;
}

export async function fetchQuotes(init?: RequestInit): Promise<Quote[]> {
  const response = await fetch(`${API_BASE}/api/v1/market/quotes`, {
    cache: "no-store",
    ...init,
  });

  if (!response.ok) {
    throw new Error(`Quotes request failed (${response.status})`);
  }

  const payload = (await response.json()) as QuotesResponse;
  return payload.data ?? [];
}

export type NewsListFilters = {
  symbol?: string;
  category?: string;
  importance?: string;
  sentiment?: string;
};

export async function fetchNews(
  take = 40,
  init?: RequestInit,
  filters?: string | NewsListFilters,
): Promise<NewsArticle[]> {
  const params = new URLSearchParams({ take: String(take) });
  const normalized =
    typeof filters === "string"
      ? { symbol: filters }
      : (filters ?? {});
  if (normalized.symbol) {
    params.set("symbol", normalized.symbol);
  }
  if (normalized.category) {
    params.set("category", normalized.category);
  }
  if (normalized.importance) {
    params.set("importance", normalized.importance);
  }
  if (normalized.sentiment) {
    params.set("sentiment", normalized.sentiment);
  }
  const response = await fetch(`${API_BASE}/api/v1/news?${params}`, {
    cache: "no-store",
    ...init,
  });

  if (!response.ok) {
    throw new Error(`News request failed (${response.status})`);
  }

  const payload = (await response.json()) as NewsResponse;
  return payload.data ?? [];
}

export async function fetchNewsProviderHealth(
  init?: RequestInit,
): Promise<NewsProviderHealth[]> {
  const response = await fetch(`${API_BASE}/api/v1/news/providers/health`, {
    cache: "no-store",
    ...init,
  });

  if (!response.ok) {
    throw new Error(`News provider health request failed (${response.status})`);
  }

  const payload = (await response.json()) as { data: NewsProviderHealth[] };
  return payload.data ?? [];
}

export async function fetchNewsBySymbols(
  symbols: string[],
  take = 20,
  init?: RequestInit,
): Promise<NewsArticle[]> {
  if (symbols.length === 0) {
    return [];
  }
  const params = new URLSearchParams({
    symbols: symbols.join(","),
    take: String(take),
  });
  const response = await fetch(`${API_BASE}/api/v1/news/by-symbols?${params}`, {
    cache: "no-store",
    ...init,
  });

  if (!response.ok) {
    throw new Error(`News by-symbols request failed (${response.status})`);
  }

  const payload = (await response.json()) as NewsResponse;
  return payload.data ?? [];
}

export type NewsImpact = {
  symbol: string;
  articleCount: number;
};

export async function fetchNewsImpact(
  hours = 24,
  take = 10,
  init?: RequestInit,
): Promise<NewsImpact[]> {
  const params = new URLSearchParams({
    hours: String(hours),
    take: String(take),
  });
  const response = await fetch(`${API_BASE}/api/v1/news/impact?${params}`, {
    cache: "no-store",
    ...init,
  });

  if (!response.ok) {
    throw new Error(`News impact request failed (${response.status})`);
  }

  const payload = (await response.json()) as { data: NewsImpact[] };
  return payload.data ?? [];
}

export async function fetchNewsHeadlines(
  take = 5,
  init?: RequestInit,
): Promise<NewsArticle[]> {
  const response = await fetch(`${API_BASE}/api/v1/news/headlines?take=${take}`, {
    cache: "no-store",
    ...init,
  });

  if (!response.ok) {
    throw new Error(`News headlines request failed (${response.status})`);
  }

  const payload = (await response.json()) as NewsResponse;
  return payload.data ?? [];
}

export async function fetchNewsById(
  id: string,
  init?: RequestInit,
): Promise<NewsArticleDetail> {
  const response = await fetch(`${API_BASE}/api/v1/news/${id}`, {
    cache: "no-store",
    ...init,
  });

  if (!response.ok) {
    throw new Error(`News detail request failed (${response.status})`);
  }

  const payload = (await response.json()) as NewsDetailResponse;
  return payload.data;
}

export async function fetchPortfolioSummary(
  baseCurrency?: string,
  init?: RequestInit,
): Promise<PortfolioSummary> {
  const query = baseCurrency ? `?baseCurrency=${encodeURIComponent(baseCurrency)}` : "";
  const response = await fetch(`${API_BASE}/api/v1/portfolio/summary${query}`, {
    cache: "no-store",
    ...init,
  });

  if (!response.ok) {
    throw new Error(`Portfolio summary request failed (${response.status})`);
  }

  const payload = (await response.json()) as PortfolioSummaryResponse;
  return payload.data;
}

export async function fetchPortfolioBookCalendar(
  baseCurrency?: string,
  init?: RequestInit,
): Promise<BookRelatedEvent[]> {
  const query = baseCurrency ? `?baseCurrency=${encodeURIComponent(baseCurrency)}` : "";
  const response = await fetch(`${API_BASE}/api/v1/portfolio/related-calendar${query}`, {
    cache: "no-store",
    ...init,
  });

  if (!response.ok) {
    throw new Error(`Portfolio related calendar request failed (${response.status})`);
  }

  const payload = (await response.json()) as BookRelatedEventsResponse;
  return payload.data;
}

export async function fetchPortfolioPerformance(
  range: string,
  baseCurrency?: string,
  init?: RequestInit,
): Promise<PortfolioPerformance> {
  const params = new URLSearchParams({ range });
  if (baseCurrency) {
    params.set("baseCurrency", baseCurrency);
  }

  const response = await fetch(`${API_BASE}/api/v1/portfolio/performance?${params}`, {
    cache: "no-store",
    ...init,
  });

  if (!response.ok) {
    throw new Error(`Portfolio performance request failed (${response.status})`);
  }

  const payload = (await response.json()) as PortfolioPerformanceResponse;
  return payload.data;
}

export async function fetchPortfolioTransactions(
  init?: RequestInit,
): Promise<PortfolioTransaction[]> {
  const response = await fetch(`${API_BASE}/api/v1/portfolio/transactions`, {
    cache: "no-store",
    ...init,
  });

  if (!response.ok) {
    throw new Error(`Portfolio transactions request failed (${response.status})`);
  }

  const payload = (await response.json()) as PortfolioTransactionsResponse;
  return payload.data ?? [];
}

export type AddPortfolioTransactionInput = {
  symbol: string;
  side: TransactionSide;
  quantity: number;
  pricePerUnit: number;
  feeAmount?: number;
  executedAt?: string;
  note?: string;
};

export async function addPortfolioTransaction(
  input: AddPortfolioTransactionInput,
): Promise<PortfolioTransaction> {
  const response = await fetch(`${API_BASE}/api/v1/portfolio/transactions`, {
    method: "POST",
    headers: { "Content-Type": "application/json" },
    body: JSON.stringify(input),
  });

  if (!response.ok) {
    const errorBody = await response.json().catch(() => null);
    throw new Error(
      (errorBody && typeof errorBody === "object" && "error" in errorBody
        ? String((errorBody as { error?: unknown }).error)
        : null) ?? `Add transaction failed (${response.status})`,
    );
  }

  const payload = (await response.json()) as PortfolioTransactionResponse;
  return payload.data;
}

export async function deletePortfolioTransaction(id: string): Promise<void> {
  const response = await fetch(
    `${API_BASE}/api/v1/portfolio/transactions/${id}`,
    { method: "DELETE" },
  );

  if (!response.ok && response.status !== 404) {
    throw new Error(`Delete transaction failed (${response.status})`);
  }
}

export async function fetchAssetChart(
  symbol: string,
  days: number,
  init?: RequestInit,
): Promise<ChartData> {
  const response = await fetch(
    `${API_BASE}/api/v1/market/quotes/${encodeURIComponent(symbol)}/chart?days=${days}`,
    { cache: "no-store", ...init },
  );

  if (response.status === 404) {
    throw new ChartUnavailableError(symbol);
  }

  if (!response.ok) {
    throw new Error(`Chart request failed (${response.status})`);
  }

  const payload = (await response.json()) as ChartResponse;
  return payload.data;
}

export class ChartUnavailableError extends Error {
  constructor(symbol: string) {
    super(`Chart data isn't available for ${symbol} yet.`);
    this.name = "ChartUnavailableError";
  }
}

/** Equity-only "fundamentals lite" (industry, exchange, market cap, logo). */
export async function fetchAssetProfile(
  symbol: string,
  init?: RequestInit,
): Promise<AssetProfile | null> {
  const response = await fetch(
    `${API_BASE}/api/v1/market/quotes/${encodeURIComponent(symbol)}/profile`,
    { cache: "no-store", ...init },
  );

  if (response.status === 404) {
    return null;
  }

  if (!response.ok) {
    throw new Error(`Asset profile request failed (${response.status})`);
  }

  const payload = (await response.json()) as AssetProfileResponse;
  return payload.data;
}

export async function fetchAssetIntelligence(
  symbol: string,
  init?: RequestInit,
): Promise<AssetIntelligence | null> {
  const response = await fetch(
    `${API_BASE}/api/v1/assets/${encodeURIComponent(symbol)}/intelligence`,
    { cache: "no-store", ...init },
  );

  if (response.status === 404) {
    return null;
  }

  if (!response.ok) {
    throw new Error(`Asset intelligence request failed (${response.status})`);
  }

  const payload = (await response.json()) as AssetIntelligenceResponse;
  return payload.data;
}

export async function fetchEconomicCalendar(init?: RequestInit): Promise<EconomicEvent[]> {
  const response = await fetch(`${API_BASE}/api/v1/calendar/events`, {
    cache: "no-store",
    ...init,
  });

  if (!response.ok) {
    throw new Error(`Economic calendar request failed (${response.status})`);
  }

  const payload = (await response.json()) as EconomicEventsResponse;
  return payload.data ?? [];
}

export async function fetchRelatedCalendar(
  symbol: string,
  init?: RequestInit,
): Promise<EconomicEvent[]> {
  const response = await fetch(
    `${API_BASE}/api/v1/calendar/related/${encodeURIComponent(symbol)}`,
    {
      cache: "no-store",
      ...init,
    },
  );

  if (!response.ok) {
    throw new Error(`Related calendar request failed (${response.status})`);
  }

  const payload = (await response.json()) as EconomicEventsResponse;
  return payload.data ?? [];
}

export type CalendarLiveStream = {
  kind: string;
  embedUrl: string;
  sourceName: string;
  sourceUrl: string | null;
  videoId: string | null;
  channelId: string | null;
  videoTitle: string | null;
  isLiveNow: boolean | null;
  scheduledStart: string | null;
  resolvedAt: string;
};

type CalendarLiveStreamResponse = {
  data: CalendarLiveStream | null;
};

export async function fetchCalendarLiveStream(
  title: string,
  currency?: string,
  eventType?: string,
  init?: RequestInit,
): Promise<CalendarLiveStream | null> {
  const params = new URLSearchParams({ title });
  if (currency) params.set("currency", currency);
  if (eventType) params.set("eventType", eventType);

  const response = await fetch(`${API_BASE}/api/v1/calendar/live-stream?${params}`, {
    cache: "no-store",
    ...init,
  });

  if (!response.ok) {
    throw new Error(`Live stream lookup failed (${response.status})`);
  }

  const payload = (await response.json()) as CalendarLiveStreamResponse;
  return payload.data ?? null;
}

export function filterByType(quotes: Quote[], type: string): Quote[] {
  return quotes.filter((q) => q.type.toLowerCase() === type.toLowerCase());
}

export function filterBySymbols(
  quotes: Quote[],
  symbols: readonly string[],
): Quote[] {
  const set = new Set(symbols);
  return quotes.filter((q) => set.has(q.symbol));
}
