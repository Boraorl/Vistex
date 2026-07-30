"use client";

import Link from "next/link";
import { useEffect, useMemo, useRef, useState } from "react";
import { fetchNewsImpact } from "@/lib/api";
import { formatPercent, formatPrice } from "@/lib/format";
import { getQuoteFreshness } from "@/lib/freshness";
import type { Quote } from "@/lib/types";

type FilterKey = "all" | "crypto" | "equity" | "bist" | "forex" | "commodity";
type SortMode = "movers" | "alpha";

const FILTERS: Array<{ key: FilterKey; label: string; type?: string }> = [
  { key: "all", label: "All" },
  { key: "crypto", label: "Crypto", type: "Crypto" },
  { key: "equity", label: "US Equities", type: "Equity" },
  { key: "bist", label: "BIST", type: "Bist" },
  { key: "forex", label: "Forex", type: "Forex" },
  { key: "commodity", label: "Commodities", type: "Commodity" },
];

/** Larger tile count for top movers. */
const BIG_TILE_COUNT = 3;
/** How long a tile keeps its "just updated" flash ring after a live price change. */
const FLASH_DURATION_MS = 900;

function tone(pct: number | null): "up" | "down" | "flat" {
  return pct === null || pct === 0 ? "flat" : pct > 0 ? "up" : "down";
}

/** Dark red → gray → dark green, banded (not linear) by |%change|. */
function heatBackground(pct: number | null): string {
  const t = tone(pct);
  if (t === "flat") {
    return "rgba(var(--flat-rgb), 0.14)";
  }
  const abs = Math.abs(pct ?? 0);
  const alpha = abs < 1 ? 0.16 : abs < 3 ? 0.3 : abs < 6 ? 0.44 : 0.62;
  const rgbVar = t === "up" ? "var(--up-rgb)" : "var(--down-rgb)";
  return `rgba(${rgbVar}, ${alpha})`;
}

/** Short, network-free asset-class tag rendered on each tile (no per-symbol logos). */
function typeTag(type: string): string {
  switch (type.toLowerCase()) {
    case "crypto":
      return "CRY";
    case "equity":
      return "EQ";
    case "bist":
      return "BIST";
    case "forex":
      return "FX";
    case "commodity":
      return "CMD";
    default:
      return type.slice(0, 3).toUpperCase();
  }
}

/** "just now" / "12s ago" / "3m ago" ticking off the last time `quotes` actually changed. */
function useUpdatedLabel(quotes: Quote[]): string {
  const [updatedAt, setUpdatedAt] = useState(() => Date.now());
  const [label, setLabel] = useState("just now");

  useEffect(() => {
    setUpdatedAt(Date.now());
  }, [quotes]);

  useEffect(() => {
    const tick = () => {
      const seconds = Math.max(0, Math.round((Date.now() - updatedAt) / 1000));
      if (seconds < 2) {
        setLabel("just now");
      } else if (seconds < 60) {
        setLabel(`${seconds}s ago`);
      } else {
        setLabel(`${Math.floor(seconds / 60)}m ago`);
      }
    };
    tick();
    const id = window.setInterval(tick, 1000);
    return () => window.clearInterval(id);
  }, [updatedAt]);

  return label;
}

/** Tracks which symbols just changed price so their tile can flash briefly. */
function useFlashOnPriceChange(quotes: Quote[]): Map<string, "up" | "down"> {
  const previousPrices = useRef<Map<string, number>>(new Map());
  const timers = useRef<Map<string, number>>(new Map());
  const [flashes, setFlashes] = useState<Map<string, "up" | "down">>(new Map());

  useEffect(() => {
    const previous = previousPrices.current;
    const next = new Map<string, number>();
    const changed: Array<[string, "up" | "down"]> = [];

    for (const quote of quotes) {
      const key = quote.symbol.toUpperCase();
      next.set(key, quote.price);
      const before = previous.get(key);
      if (before !== undefined && before !== quote.price) {
        changed.push([key, quote.price > before ? "up" : "down"]);
      }
    }
    previousPrices.current = next;

    if (changed.length === 0) {
      return;
    }

    setFlashes((current) => {
      const updated = new Map(current);
      for (const [key, direction] of changed) {
        updated.set(key, direction);
      }
      return updated;
    });

    for (const [key] of changed) {
      const existingTimer = timers.current.get(key);
      if (existingTimer) {
        window.clearTimeout(existingTimer);
      }
      const timeoutId = window.setTimeout(() => {
        setFlashes((current) => {
          if (!current.has(key)) {
            return current;
          }
          const updated = new Map(current);
          updated.delete(key);
          return updated;
        });
        timers.current.delete(key);
      }, FLASH_DURATION_MS);
      timers.current.set(key, timeoutId);
    }
  }, [quotes]);

  useEffect(() => {
    const activeTimers = timers.current;
    return () => {
      for (const id of activeTimers.values()) {
        window.clearTimeout(id);
      }
    };
  }, []);

  return flashes;
}

function HeatmapTile({
  quote,
  flash,
  large,
  nowMs,
  articleCount,
}: {
  quote: Quote;
  flash: "up" | "down" | undefined;
  large: boolean;
  nowMs: number;
  articleCount?: number;
}) {
  const t = tone(quote.changePercent24h);
  const fresh = getQuoteFreshness(quote.quotedAt, nowMs, quote.source, quote.type);
  const impactTitle =
    articleCount && articleCount > 0
      ? `${articleCount} linked stor${articleCount === 1 ? "y" : "ies"} · 24h`
      : `Open ${quote.symbol}`;

  return (
    <Link
      href={`/asset/${quote.symbol}`}
      className={`heatmap__tile${large ? " heatmap__tile--lg" : ""}`}
      title={impactTitle}
      data-tone={t}
      data-flash={flash}
      data-fresh={fresh?.tone ?? "stale"}
      style={{ background: heatBackground(quote.changePercent24h) }}
    >
      <span className="heatmap__tile-tag">{typeTag(quote.type)}</span>
      {articleCount && articleCount > 0 ? (
        <span className="heatmap__tile-impact" aria-label={impactTitle}>
          {articleCount}
        </span>
      ) : null}
      <span
        className={`heatmap__tile-live${fresh ? ` heatmap__tile-live--${fresh.tone}` : ""}`}
        aria-hidden
      />
      <span className="heatmap__symbol">{quote.symbol}</span>
      <span className="heatmap__price">{formatPrice(quote.price, quote.quoteCurrency)}</span>
      <span className={`heatmap__change heatmap__change--${t}`}>
        {formatPercent(quote.changePercent24h)}
      </span>
      <span className="heatmap__tile-arrow" aria-hidden>
        ↗
      </span>
    </Link>
  );
}

function MoverStat({
  label,
  quote,
  tone: statTone,
}: {
  label: string;
  quote: Quote | null;
  tone: "up" | "down";
}) {
  if (!quote) {
    return null;
  }

  return (
    <Link href={`/asset/${quote.symbol}`} className={`heatmap__stat heatmap__stat--${statTone}`}>
      <span className="heatmap__stat-label">{label}</span>
      <span className="heatmap__stat-value">
        {quote.symbol} {formatPercent(quote.changePercent24h)}
      </span>
    </Link>
  );
}

type Props = {
  quotes: Quote[];
  loading: boolean;
};

export function MarketHeatmap({ quotes, loading }: Props) {
  const [filter, setFilter] = useState<FilterKey>("all");
  const [sortMode, setSortMode] = useState<SortMode>("movers");
  const [nowMs, setNowMs] = useState(() => Date.now());
  const [impactBySymbol, setImpactBySymbol] = useState<Map<string, number>>(() => new Map());
  const flashes = useFlashOnPriceChange(quotes);
  const updatedLabel = useUpdatedLabel(quotes);

  useEffect(() => {
    const id = window.setInterval(() => setNowMs(Date.now()), 15_000);
    return () => window.clearInterval(id);
  }, []);

  useEffect(() => {
    const controller = new AbortController();
    void fetchNewsImpact(24, 80, { signal: controller.signal })
      .then((rows) => {
        if (controller.signal.aborted) return;
        const map = new Map<string, number>();
        for (const row of rows) {
          map.set(row.symbol.toUpperCase(), row.articleCount);
        }
        setImpactBySymbol(map);
      })
      .catch(() => {
        if (!controller.signal.aborted) {
          setImpactBySymbol(new Map());
        }
      });
    return () => controller.abort();
  }, []);

  const filtered = useMemo(() => {
    const activeType = FILTERS.find((f) => f.key === filter)?.type;
    const base = activeType
      ? quotes.filter((q) => q.type.toLowerCase() === activeType.toLowerCase())
      : quotes;

    return [...base].sort((a, b) => {
      if (sortMode === "alpha") {
        return a.symbol.localeCompare(b.symbol, "en", { sensitivity: "base" });
      }
      // No market-cap data; sort by biggest absolute daily move, alphabetical tiebreak.
      const magA = Math.abs(a.changePercent24h ?? 0);
      const magB = Math.abs(b.changePercent24h ?? 0);
      if (magA !== magB) {
        return magB - magA;
      }
      return a.symbol.localeCompare(b.symbol, "en", { sensitivity: "base" });
    });
  }, [quotes, filter, sortMode]);

  const { topGainer, topLoser } = useMemo(() => {
    let gainer: Quote | null = null;
    let loser: Quote | null = null;
    for (const q of filtered) {
      const pct = q.changePercent24h;
      if (pct === null) {
        continue;
      }
      if (pct > 0 && (!gainer || pct > (gainer.changePercent24h ?? -Infinity))) {
        gainer = q;
      }
      if (pct < 0 && (!loser || pct < (loser.changePercent24h ?? Infinity))) {
        loser = q;
      }
    }
    return { topGainer: gainer, topLoser: loser };
  }, [filtered]);

  const isEmpty = !loading && filtered.length === 0;
  const showSkeleton = loading && quotes.length === 0;
  const activeFilterLabel = FILTERS.find((f) => f.key === filter)?.label ?? "All";

  return (
    <section className="heatmap">
      <div className="heatmap__head">
        <div className="heatmap__heading">
          <h2 className="heatmap__title">
            Market Heatmap
            <span className="heatmap__live-badge">
              <span className="live-dot live-dot--sm" aria-hidden />
              Live
            </span>
          </h2>
        </div>

        <div className="heatmap__count">
          <span className="heatmap__count-main">
            {activeFilterLabel} · {filtered.length} Asset{filtered.length === 1 ? "" : "s"}
          </span>
          <span className="heatmap__count-sub">Updated {updatedLabel}</span>
        </div>
      </div>

      <div className="heatmap__toolbar">
        <div className="heatmap__filters" role="tablist" aria-label="Filter heatmap by asset class">
          {FILTERS.map((f) => (
            <button
              key={f.key}
              type="button"
              role="tab"
              aria-selected={filter === f.key}
              className={`heatmap__filter${filter === f.key ? " heatmap__filter--active" : ""}`}
              onClick={() => setFilter(f.key)}
            >
              {f.label}
            </button>
          ))}
        </div>

        <div className="heatmap__sort">
          <span className="heatmap__sort-label">Sort:</span>
          <button
            type="button"
            className={`heatmap__filter${sortMode === "movers" ? " heatmap__filter--active" : ""}`}
            onClick={() => setSortMode("movers")}
          >
            Movers
          </button>
          <button
            type="button"
            className={`heatmap__filter${sortMode === "alpha" ? " heatmap__filter--active" : ""}`}
            onClick={() => setSortMode("alpha")}
          >
            A–Z
          </button>
        </div>
      </div>

      {topGainer || topLoser ? (
        <div className="heatmap__stats">
          <MoverStat label="Top Gainer" quote={topGainer} tone="up" />
          <MoverStat label="Biggest Loser" quote={topLoser} tone="down" />
        </div>
      ) : null}

      {showSkeleton ? (
        <div className="heatmap__grid">
          {Array.from({ length: 18 }, (_, i) => (
            <div key={i} className="heatmap__tile heatmap__tile--skeleton" />
          ))}
        </div>
      ) : isEmpty ? (
        <p className="empty empty--inset">No assets in this filter yet.</p>
      ) : (
        <div className="heatmap__grid">
          {filtered.map((quote, index) => (
            <HeatmapTile
              key={quote.symbol}
              quote={quote}
              flash={flashes.get(quote.symbol.toUpperCase())}
              large={sortMode === "movers" && index < BIG_TILE_COUNT}
              nowMs={nowMs}
              articleCount={impactBySymbol.get(quote.symbol.toUpperCase())}
            />
          ))}
        </div>
      )}
    </section>
  );
}
