"use client";

import { useEffect, useState } from "react";
import { PriceChart } from "@/components/PriceChart";
import { fetchPortfolioPerformance } from "@/lib/api";
import { formatPrice } from "@/lib/format";
import type { PortfolioPerformance, PortfolioPerformanceRange } from "@/lib/types";

const RANGES: { key: PortfolioPerformanceRange; label: string }[] = [
  { key: "1d", label: "1D" },
  { key: "7d", label: "7D" },
  { key: "30d", label: "30D" },
  { key: "all", label: "All" },
];

type Props = {
  baseCurrency: string;
  /** Bump this (e.g. holdings count + tx count) to refetch after the ledger changes. */
  refreshKey: string;
};

export function PortfolioPerformanceChart({ baseCurrency, refreshKey }: Props) {
  const [range, setRange] = useState<PortfolioPerformanceRange>("30d");
  const [data, setData] = useState<PortfolioPerformance | null>(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    let cancelled = false;
    setLoading(true);

    fetchPortfolioPerformance(range, baseCurrency)
      .then((result) => {
        if (!cancelled) {
          setData(result);
          setError(null);
        }
      })
      .catch((err) => {
        if (!cancelled) {
          setError(err instanceof Error ? err.message : "Failed to load performance.");
        }
      })
      .finally(() => {
        if (!cancelled) {
          setLoading(false);
        }
      });

    return () => {
      cancelled = true;
    };
  }, [range, baseCurrency, refreshKey]);

  const points = (data?.points ?? []).map((p) => ({
    timestampMs: new Date(p.timestampUtc).getTime(),
    price: p.totalValueBase,
  }));

  const formatTime = (ms: number) => {
    const date = new Date(ms);
    return range === "1d"
      ? date.toLocaleTimeString([], { hour: "2-digit", minute: "2-digit" })
      : date.toLocaleDateString([], { month: "short", day: "numeric" });
  };

  const isEmpty = !loading && (data?.coverage === "Empty" || points.length === 0);
  const coverage = data?.coverage ?? null;

  return (
    <section className="portfolio-performance">
      <div className="portfolio-performance__head">
        <h2 className="portfolio-section-title">Performance</h2>
        <div className="range-toggle" role="tablist" aria-label="Performance range">
          {RANGES.map((r) => (
            <button
              key={r.key}
              type="button"
              role="tab"
              aria-selected={range === r.key}
              className={`range-toggle__option${range === r.key ? " range-toggle__option--active" : ""}`}
              onClick={() => setRange(r.key)}
            >
              {r.label}
            </button>
          ))}
        </div>
      </div>

      {!loading && coverage ? (
        <p
          className={`portfolio-performance__coverage portfolio-performance__coverage--${coverage.toLowerCase()}`}
          title={
            coverage === "Partial"
              ? "Window starts at your first transaction, or some marks use local/FX fallback."
              : coverage === "Empty"
                ? "Not enough ledger + price history for this range."
                : "Marks cover the full selected window."
          }
        >
          {coverage === "Full"
            ? "Full coverage"
            : coverage === "Partial"
              ? "Partial coverage — from first transaction / available marks"
              : "Empty coverage"}
        </p>
      ) : null}

      {!loading && coverage === "Partial" ? (
        <p className="portfolio-performance__note">
          1D/7D need continuous marks across the window. We never invent prices — gaps stay
          honest as Partial.
        </p>
      ) : null}

      {error ? <p className="error-banner">{error}</p> : null}

      {loading ? (
        <div className="price-chart price-chart--empty">Loading performance…</div>
      ) : isEmpty ? (
        <p className="empty empty--inset">
          Not enough history yet — add a transaction to start tracking performance.
        </p>
      ) : (
        <PriceChart
          points={points}
          formatPrice={(value) => formatPrice(value, baseCurrency)}
          formatTime={formatTime}
        />
      )}
    </section>
  );
}
