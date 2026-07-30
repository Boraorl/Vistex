"use client";

import { useEffect, useMemo, useState } from "react";
import { useSearchParams } from "next/navigation";
import { NewsList } from "@/components/NewsList";
import { NewsProviderHealthStrip } from "@/components/NewsProviderHealthStrip";
import { PageSearch } from "@/components/PageSearch";
import { PageShell } from "@/components/PageShell";
import { EmptyState, ErrorState } from "@/components/StatusPanel";
import { useLiveNews } from "@/hooks/useLiveNews";
import { fetchNews } from "@/lib/api";
import type { NewsArticle } from "@/lib/types";

const CATEGORIES = ["Macro", "Equity", "Crypto", "FX", "Commodity"] as const;
const IMPORTANCE = ["High", "Medium", "Low"] as const;
const SENTIMENTS = ["Positive", "Neutral", "Negative"] as const;

export default function NewsPageClient() {
  const { articles, error, loading, softFail } = useLiveNews();
  const searchParams = useSearchParams();
  const symbolFilter = searchParams.get("symbol")?.trim().toUpperCase() ?? "";
  const [query, setQuery] = useState("");
  const [category, setCategory] = useState("");
  const [importance, setImportance] = useState("");
  const [sentiment, setSentiment] = useState("");
  const [filteredArticles, setFilteredArticles] = useState<NewsArticle[] | null>(null);
  const [filterLoading, setFilterLoading] = useState(false);
  const [filterError, setFilterError] = useState<string | null>(null);

  const hasServerFilters = Boolean(symbolFilter || category || importance || sentiment);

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

      {error && !hasServerFilters ? (
        <ErrorState title="News unavailable" message={error} />
      ) : null}
      {filterError ? <ErrorState title="Filter failed" message={filterError} /> : null}
      {softFail && !error && !hasServerFilters ? (
        <p className="soft-fail-banner" role="status">
          Showing last good headlines — news refresh failed.
        </p>
      ) : null}
      <NewsProviderHealthStrip />
      {busy ? <p className="empty">Loading…</p> : null}
      {!busy && list.length === 0 && !error && !filterError ? (
        <EmptyState
          title="No headlines match"
          body={
            hasServerFilters
              ? "Try clearing category, importance, or sentiment filters."
              : "Feeds may still be ingesting — check Feed status below the filters, or retry shortly."
          }
        />
      ) : null}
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
