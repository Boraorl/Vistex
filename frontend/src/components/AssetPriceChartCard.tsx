"use client";

import { useEffect, useMemo, useState } from "react";
import { ChartUnavailableError, fetchAssetChart } from "@/lib/api";
import { formatPercent, formatPrice } from "@/lib/format";
import { PriceChart } from "@/components/PriceChart";
import type { ChartPoint } from "@/lib/types";

export type ChartTarget = {
  symbol: string;
  name: string;
  quoteCurrency: string;
};

type Props = {
  target: ChartTarget;
};

const RANGES: { label: string; days: number }[] = [
  { label: "24H", days: 1 },
  { label: "7D", days: 7 },
  { label: "30D", days: 30 },
  { label: "90D", days: 90 },
  { label: "1Y", days: 365 },
];

function formatTimeForRange(timestampMs: number, days: number): string {
  const date = new Date(timestampMs);
  if (days <= 1) {
    return date.toLocaleTimeString("en-US", { hour: "2-digit", minute: "2-digit" });
  }
  return date.toLocaleDateString("en-US", { month: "short", day: "numeric" });
}

/**
 * Price + range-tabbed chart, with live stats over the selected window.
 * Used both inline on the asset detail page and (previously) inside the
 * chart modal — kept dependency-free of any dialog chrome so it drops into
 * either context.
 */
export function AssetPriceChartCard({ target }: Props) {
  const [days, setDays] = useState(7);
  const [points, setPoints] = useState<ChartPoint[] | null>(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [loadedAt, setLoadedAt] = useState<Date | null>(null);

  useEffect(() => {
    let cancelled = false;
    setLoading(true);
    setError(null);

    fetchAssetChart(target.symbol, days)
      .then((data) => {
        if (!cancelled) {
          setPoints(data.points);
          setLoadedAt(new Date());
        }
      })
      .catch((err: unknown) => {
        if (cancelled) return;
        setPoints(null);
        setError(
          err instanceof ChartUnavailableError
            ? "Historical chart isn't available for this asset class yet — free-tier providers don't expose it. Crypto charts are live."
            : "Couldn't load chart data right now — try again in a moment.",
        );
      })
      .finally(() => {
        if (!cancelled) {
          setLoading(false);
        }
      });

    return () => {
      cancelled = true;
    };
  }, [target.symbol, days]);

  const stats = useMemo(() => {
    if (!points || points.length === 0) {
      return null;
    }
    const first = points[0]!.price;
    const last = points[points.length - 1]!.price;
    const change = last - first;
    const changePercent = first !== 0 ? (change / first) * 100 : null;
    return { last, change, changePercent };
  }, [points]);

  const tone = stats && stats.change !== 0 ? (stats.change > 0 ? "up" : "down") : "flat";

  return (
    <div className="asset-chart-card">
      <div className="chart-modal__stats">
        {stats ? (
          <>
            <span className="chart-modal__price">{formatPrice(stats.last, target.quoteCurrency)}</span>
            <span className={`chart-modal__change chart-modal__change--${tone}`}>
              {stats.change > 0 ? "▲" : stats.change < 0 ? "▼" : "•"}{" "}
              {formatPrice(Math.abs(stats.change), target.quoteCurrency)} ({formatPercent(stats.changePercent)})
            </span>
          </>
        ) : (
          <span className="chart-modal__price chart-modal__price--placeholder">—</span>
        )}
      </div>

      <div className="chart-modal__ranges" role="tablist">
        {RANGES.map((range) => (
          <button
            key={range.days}
            type="button"
            role="tab"
            aria-selected={days === range.days}
            className={
              days === range.days ? "chart-modal__range chart-modal__range--active" : "chart-modal__range"
            }
            onClick={() => setDays(range.days)}
          >
            {range.label}
          </button>
        ))}
      </div>

      <div className="chart-modal__body">
        {loading ? (
          <div className="chart-modal__loading">Loading chart…</div>
        ) : error ? (
          <p className="chart-modal__error">{error}</p>
        ) : (
          <PriceChart
            points={points ?? []}
            formatPrice={(price) => formatPrice(price, target.quoteCurrency)}
            formatTime={(t) => formatTimeForRange(t, days)}
          />
        )}
      </div>

      {!loading && !error && loadedAt ? (
        <p className="chart-modal__meta">
          Fetched live from CoinGecko when this loaded ·{" "}
          {loadedAt.toLocaleTimeString("en-GB", { hour: "2-digit", minute: "2-digit", second: "2-digit" })}
          {points && points.length > 0
            ? ` · last point ${formatTimeForRange(points[points.length - 1]!.timestampMs, days)}`
            : null}
        </p>
      ) : null}
    </div>
  );
}
