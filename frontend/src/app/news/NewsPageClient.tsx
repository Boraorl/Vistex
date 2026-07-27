"use client";

import { useEffect, useMemo, useState } from "react";
import { useSearchParams } from "next/navigation";
import { NewsList } from "@/components/NewsList";
import { PageSearch } from "@/components/PageSearch";
import { PageShell } from "@/components/PageShell";
import { useLiveNews } from "@/hooks/useLiveNews";
import { fetchNews, fetchNewsProviderHealth } from "@/lib/api";
import type { NewsArticle, NewsProviderHealth } from "@/lib/types";

const CATEGORIES = ["Macro", "Equity", "Crypto", "FX", "Commodity"] as const;
const IMPORTANCE = ["High", "Medium", "Low"] as const;
const SENTIMENTS = ["Positive", "Neutral", "Negative"] as const;

export default function NewsPageClient() {
  const { articles, error, loading } = useLiveNews();
  const searchParams = useSearchParams();
  const symbolFilter = searchParams.get("symbol")?.trim().toUpperCase() ?? "";
  const [query, setQuery] = useState("");
  const [category, setCategory] = useState("");
  const [importance, setImportance] = useState("");
  const [sentiment, setSentiment] = useState("");
  const [filteredArticles, setFilteredArticles] = useState<NewsArticle[] | null>(null);
  const [filterLoading, setFilterLoading] = useState(false);
  const [filterError, setFilterError] = useState<string | null>(null);
  const [providers, setProviders] = useState<NewsProviderHealth[]>([]);

  const hasServerFilters = Boolean(symbolFilter || category || importance || sentiment);

  useEffect(() => {
    const controller = new AbortController();
    void fetchNewsProviderHealth({ signal: controller.signal })
      .then((data) => {
        if (!controller.signal.aborted) {
          setProviders(data);
        }
      })
      .catch(() => {
        /* optional strip — ignore failures */
      });
    return () => controller.abort();
  }, []);

  useEffect(() => {
    if (!hasServerFilters) {
      setFilteredArticles(null);
      setFilterError(null);
      return;
    }

    const controller = new AbortController();
    setFilterLoading(true);
    void fetchNews(40, { signal: controller.signal }, {
      symbol: symbolFilter || undefined,
      category: category || undefined,
      importance: importance || undefined,
      sentiment: sentiment || undefined,
    })
      .then((data) => {
        if (!controller.signal.aborted) {
          setFilteredArticles(data);
          setFilterError(null);
        }
      })
      .catch((err) => {
        if (!controller.signal.aborted) {
          setFilterError(err instanceof Error ? err.message : "Failed to load filtered news");
          setFilteredArticles([]);
        }
      })
      .finally(() => {
        if (!controller.signal.aborted) {
          setFilterLoading(false);
        }
      });

    return () => controller.abort();
  }, [hasServerFilters, symbolFilter, category, importance, sentiment]);

  const list = useMemo(() => {
    const base = hasServerFilters ? (filteredArticles ?? []) : articles;
    const q = query.trim().toLowerCase();
    if (!q) {
      return base;
    }
    return base.filter(
      (a) =>
        a.title.toLowerCase().includes(q) ||
        a.source.toLowerCase().includes(q) ||
        (a.summary?.toLowerCase().includes(q) ?? false),
    );
  }, [hasServerFilters, filteredArticles, articles, query]);

  const title = symbolFilter ? `News · ${symbolFilter}` : "News";
  const busy = hasServerFilters
    ? filterLoading && (filteredArticles?.length ?? 0) === 0
    : loading && articles.length === 0;

  return (
    <PageShell
      title={title}
      reveal={false}
      toolbar={
        <PageSearch
          value={query}
          onChange={setQuery}
          placeholder="Search headlines…"
        />
      }
    >
      <div className="news-filters" role="group" aria-label="News filters">
        <FilterRow
          label="Category"
          value={category}
          options={CATEGORIES}
          onChange={setCategory}
        />
        <FilterRow
          label="Importance"
          value={importance}
          options={IMPORTANCE}
          onChange={setImportance}
        />
        <FilterRow
          label="Sentiment"
          value={sentiment}
          options={SENTIMENTS}
          onChange={setSentiment}
        />
      </div>

      {providers.length > 0 ? (
        <div className="news-provider-strip" aria-label="News feed health">
          {providers.map((p) => (
            <span
              key={p.providerName}
              className={`news-provider-chip news-provider-chip--${p.status.toLowerCase()}`}
              title={p.lastError ?? `${p.lastItemCount} items · ${p.lastLatencyMs}ms`}
            >
              {p.providerName}
              <span className="news-provider-chip__status">{p.status}</span>
            </span>
          ))}
        </div>
      ) : null}

      {error && !hasServerFilters ? <p className="error-banner">{error}</p> : null}
      {filterError ? <p className="error-banner">{filterError}</p> : null}
      {busy ? <p className="empty">Loading…</p> : null}
      <NewsList articles={list} loading={busy} />
    </PageShell>
  );
}

function FilterRow({
  label,
  value,
  options,
  onChange,
}: {
  label: string;
  value: string;
  options: readonly string[];
  onChange: (value: string) => void;
}) {
  return (
    <div className="news-filters__row">
      <span className="news-filters__label">{label}</span>
      <div className="news-filters__chips">
        <button
          type="button"
          className={`heatmap__filter${value === "" ? " heatmap__filter--active" : ""}`}
          onClick={() => onChange("")}
        >
          All
        </button>
        {options.map((opt) => (
          <button
            key={opt}
            type="button"
            className={`heatmap__filter${value === opt ? " heatmap__filter--active" : ""}`}
            onClick={() => onChange(opt)}
          >
            {opt}
          </button>
        ))}
      </div>
    </div>
  );
}
