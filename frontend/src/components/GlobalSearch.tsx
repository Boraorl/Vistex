"use client";

import { useRouter } from "next/navigation";
import { useEffect, useMemo, useRef, useState } from "react";
import { useLiveNews, useLiveQuotes } from "@/hooks/useLiveQuotes";
import { formatPercent, formatPrice } from "@/lib/format";

type Props = {
  onClose: () => void;
};

type ResultItem =
  | {
      kind: "quote";
      key: string;
      symbol: string;
      name: string;
      price: number;
      quoteCurrency: string;
      changePercent: number | null;
    }
  | { kind: "news"; key: string; id: string; title: string; source: string };

/**
 * Cmd/Ctrl+K search over data we already have client-side (live quotes +
 * headlines) — no extra network round-trip needed.
 */
export function GlobalSearch({ onClose }: Props) {
  const router = useRouter();
  const { quotes } = useLiveQuotes();
  const { articles } = useLiveNews();
  const [query, setQuery] = useState("");
  const [activeIndex, setActiveIndex] = useState(0);
  const inputRef = useRef<HTMLInputElement>(null);

  useEffect(() => {
    inputRef.current?.focus();
  }, []);

  useEffect(() => {
    document.body.style.overflow = "hidden";
    return () => {
      document.body.style.overflow = "";
    };
  }, []);

  const results = useMemo<ResultItem[]>(() => {
    const q = query.trim().toLowerCase();
    if (!q) {
      return [];
    }

    const quoteResults: ResultItem[] = quotes
      .filter(
        (quote) =>
          quote.symbol.toLowerCase().includes(q) || quote.name.toLowerCase().includes(q),
      )
      .slice(0, 8)
      .map((quote) => ({
        kind: "quote" as const,
        key: `q:${quote.symbol}`,
        symbol: quote.symbol,
        name: quote.name,
        price: quote.price,
        quoteCurrency: quote.quoteCurrency,
        changePercent: quote.changePercent24h,
      }));

    const newsResults: ResultItem[] = articles
      .filter((article) => article.title.toLowerCase().includes(q))
      .slice(0, 5)
      .map((article) => ({
        kind: "news" as const,
        key: `n:${article.id}`,
        id: article.id,
        title: article.title,
        source: article.source,
      }));

    return [...quoteResults, ...newsResults];
  }, [query, quotes, articles]);

  useEffect(() => {
    setActiveIndex(0);
  }, [results.length]);

  const select = (item: ResultItem) => {
    if (item.kind === "quote") {
      router.push(`/asset/${item.symbol}`);
    } else {
      router.push(`/news/${item.id}`);
    }
    onClose();
  };

  const onKeyDown = (event: React.KeyboardEvent) => {
    if (event.key === "Escape") {
      onClose();
    } else if (event.key === "ArrowDown") {
      event.preventDefault();
      setActiveIndex((i) => Math.min(i + 1, Math.max(results.length - 1, 0)));
    } else if (event.key === "ArrowUp") {
      event.preventDefault();
      setActiveIndex((i) => Math.max(i - 1, 0));
    } else if (event.key === "Enter") {
      event.preventDefault();
      const item = results[activeIndex];
      if (item) {
        select(item);
      }
    }
  };

  return (
    <div className="global-search__backdrop" onMouseDown={onClose}>
      <div
        className="global-search"
        role="dialog"
        aria-modal="true"
        aria-label="Search"
        onMouseDown={(e) => e.stopPropagation()}
      >
        <div className="global-search__input-row">
          <span className="global-search__icon" aria-hidden>
            ⌘K
          </span>
          <input
            ref={inputRef}
            className="global-search__input"
            value={query}
            onChange={(e) => setQuery(e.target.value)}
            onKeyDown={onKeyDown}
            placeholder="Search symbols, names, or news…"
            aria-label="Search"
          />
          <button type="button" className="global-search__close" onClick={onClose} aria-label="Close search">
            ✕
          </button>
        </div>

        <div className="global-search__results">
          {query.trim() === "" ? (
            <p className="global-search__hint">Type to search live quotes and headlines.</p>
          ) : results.length === 0 ? (
            <p className="global-search__hint">No matches for &ldquo;{query}&rdquo;.</p>
          ) : (
            results.map((item, index) => (
              <button
                key={item.key}
                type="button"
                className={
                  index === activeIndex
                    ? "global-search__result global-search__result--active"
                    : "global-search__result"
                }
                onMouseEnter={() => setActiveIndex(index)}
                onClick={() => select(item)}
              >
                {item.kind === "quote" ? (
                  <>
                    <span className="global-search__result-main">
                      <span className="global-search__result-symbol">{item.symbol}</span>
                      <span className="global-search__result-name">{item.name}</span>
                    </span>
                    <span className="global-search__result-side">
                      <span>{formatPrice(item.price, item.quoteCurrency)}</span>
                      <span
                        className={`change--${
                          item.changePercent === null || item.changePercent === 0
                            ? "flat"
                            : item.changePercent > 0
                              ? "up"
                              : "down"
                        }`}
                      >
                        {formatPercent(item.changePercent)}
                      </span>
                    </span>
                  </>
                ) : (
                  <>
                    <span className="global-search__result-main">
                      <span className="global-search__result-badge">News</span>
                      <span className="global-search__result-name">{item.title}</span>
                    </span>
                    <span className="global-search__result-side">
                      <span className="muted">{item.source}</span>
                    </span>
                  </>
                )}
              </button>
            ))
          )}
        </div>
      </div>
    </div>
  );
}
