"use client";

import {
  createContext,
  useCallback,
  useContext,
  useEffect,
  useMemo,
  useState,
  type ReactNode,
} from "react";
import { fetchNews, fetchQuotes } from "@/lib/api";
import { acquireMarketHub, onHubEvent, releaseMarketHub } from "@/lib/marketHub";
import type { NewsArticle, Quote } from "@/lib/types";

const QUOTE_POLL_MS = 5_000;
const NEWS_POLL_MS = 30_000;

let cachedQuotes: Quote[] = [];
let cachedNews: NewsArticle[] = [];

/** Union by symbol — never drop previously known prices on a partial payload. */
function mergeQuotes(previous: Quote[], incoming: Quote[]): Quote[] {
  if (incoming.length === 0) {
    return previous;
  }
  if (previous.length === 0) {
    return incoming;
  }

  const map = new Map<string, Quote>();
  for (const quote of previous) {
    map.set(quote.symbol.toUpperCase(), quote);
  }
  for (const quote of incoming) {
    map.set(quote.symbol.toUpperCase(), quote);
  }
  return Array.from(map.values());
}

/** Investing.com blocks article scraping; keep them out of the in-app reader. */
function isInAppReadableNews(article: NewsArticle): boolean {
  if (!article?.id || !article.url) {
    return false;
  }
  if (article.source.trim().toLowerCase() === "investing.com") {
    return false;
  }
  try {
    const path = new URL(article.url).pathname.toLowerCase();
    return !/\.(jpg|jpeg|png|webp|gif|svg)$/i.test(path);
  } catch {
    return false;
  }
}

type MarketLiveValue = {
  quotes: Quote[];
  quotesError: string | null;
  quotesLoading: boolean;
  articles: NewsArticle[];
  newsError: string | null;
  newsLoading: boolean;
};

const MarketLiveContext = createContext<MarketLiveValue | null>(null);

export function MarketLiveProvider({ children }: { children: ReactNode }) {
  const [quotes, setQuotes] = useState<Quote[]>(() => cachedQuotes);
  const [quotesError, setQuotesError] = useState<string | null>(null);
  const [quotesLoading, setQuotesLoading] = useState(() => cachedQuotes.length === 0);

  const [articles, setArticles] = useState<NewsArticle[]>(() => cachedNews);
  const [newsError, setNewsError] = useState<string | null>(null);
  const [newsLoading, setNewsLoading] = useState(() => cachedNews.length === 0);

  const applyQuotes = useCallback((incoming: Quote[]) => {
    if (incoming.length === 0) {
      return;
    }
    const next = mergeQuotes(cachedQuotes, incoming);
    cachedQuotes = next;
    setQuotes(next);
    setQuotesError(null);
    setQuotesLoading(false);
  }, []);

  const loadQuotes = useCallback(
    async (signal?: AbortSignal) => {
      try {
        const data = await fetchQuotes({ signal });
        if (signal?.aborted) {
          return;
        }
        applyQuotes(data);
      } catch (err) {
        if (signal?.aborted) {
          return;
        }
        // Keep showing last good quotes; only surface error if we have nothing.
        if (cachedQuotes.length === 0) {
          setQuotesError(err instanceof Error ? err.message : "Failed to load quotes");
        }
      } finally {
        if (!signal?.aborted) {
          setQuotesLoading(false);
        }
      }
    },
    [applyQuotes],
  );

  const loadNews = useCallback(async (signal?: AbortSignal) => {
    try {
      const data = await fetchNews(80, { signal });
      if (signal?.aborted) {
        return;
      }
      const readable = data.filter(isInAppReadableNews);
      cachedNews = readable;
      setArticles(readable);
      setNewsError(null);
    } catch (err) {
      if (signal?.aborted) {
        return;
      }
      if (cachedNews.length === 0) {
        setNewsError(err instanceof Error ? err.message : "Failed to load news");
      }
    } finally {
      if (!signal?.aborted) {
        setNewsLoading(false);
      }
    }
  }, []);

  useEffect(() => {
    const controller = new AbortController();
    void loadQuotes(controller.signal);
    void loadNews(controller.signal);

    let unsubscribeQuotes: (() => void) | undefined;
    let unsubscribeNews: (() => void) | undefined;
    let cancelled = false;

    void (async () => {
      const hub = await acquireMarketHub();
      if (cancelled || !hub) {
        return;
      }

      unsubscribeQuotes = onHubEvent<Quote[]>(hub, "quotesUpdated", (payload) => {
        if (!Array.isArray(payload) || payload.length === 0) {
          return;
        }
        applyQuotes(payload);
      });

      unsubscribeNews = onHubEvent<NewsArticle[]>(hub, "newsUpdated", (incoming) => {
        if (!Array.isArray(incoming) || incoming.length === 0) {
          return;
        }
        setArticles((prev) => {
          const map = new Map(prev.map((a) => [a.id, a]));
          for (const article of incoming) {
            if (article?.id && isInAppReadableNews(article)) {
              map.set(article.id, article);
            }
          }
          const next = Array.from(map.values())
            .filter(isInAppReadableNews)
            .sort(
              (a, b) =>
                new Date(b.publishedAt).getTime() -
                new Date(a.publishedAt).getTime(),
            )
            .slice(0, 80);
          cachedNews = next;
          return next;
        });
        setNewsLoading(false);
      });
    })();

    const quotePoll = window.setInterval(() => {
      void loadQuotes();
    }, QUOTE_POLL_MS);
    const newsPoll = window.setInterval(() => {
      void loadNews();
    }, NEWS_POLL_MS);

    return () => {
      cancelled = true;
      controller.abort();
      window.clearInterval(quotePoll);
      window.clearInterval(newsPoll);
      unsubscribeQuotes?.();
      unsubscribeNews?.();
      releaseMarketHub();
    };
  }, [loadQuotes, loadNews, applyQuotes]);

  const value = useMemo(
    () => ({
      quotes,
      quotesError,
      quotesLoading,
      articles,
      newsError,
      newsLoading,
    }),
    [quotes, quotesError, quotesLoading, articles, newsError, newsLoading],
  );

  return (
    <MarketLiveContext.Provider value={value}>{children}</MarketLiveContext.Provider>
  );
}

function useMarketLive(): MarketLiveValue {
  const ctx = useContext(MarketLiveContext);
  if (!ctx) {
    throw new Error("useMarketLive must be used within MarketLiveProvider");
  }
  return ctx;
}

export function useLiveQuotes(): {
  quotes: Quote[];
  error: string | null;
  loading: boolean;
} {
  const { quotes, quotesError, quotesLoading } = useMarketLive();
  return { quotes, error: quotesError, loading: quotesLoading };
}

export function useLiveNews(): {
  articles: NewsArticle[];
  error: string | null;
  loading: boolean;
} {
  const { articles, newsError, newsLoading } = useMarketLive();
  return { articles, error: newsError, loading: newsLoading };
}
