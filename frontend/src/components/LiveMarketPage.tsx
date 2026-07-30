"use client";

import Link from "next/link";
import { useEffect, useMemo, useRef, useState } from "react";
import { HomeHero } from "@/components/HomeHero";
import { HomeNewsCarousel } from "@/components/HomeNewsCarousel";
import { MarketHeatmap } from "@/components/MarketHeatmap";
import { PageSearch } from "@/components/PageSearch";
import { PageShell } from "@/components/PageShell";
import { usePreferences } from "@/components/PreferencesProvider";
import { Reveal } from "@/components/Reveal";
import { useLiveQuotes } from "@/hooks/useLiveQuotes";
import { filterByType } from "@/lib/api";
import { formatPercent, formatPrice } from "@/lib/format";
import { HOME_SECTIONS } from "@/lib/homeSections";
import type { Quote } from "@/lib/types";

export type MarketMode =
  | "all"
  | "equity"
  | "bist"
  | "forex"
  | "crypto"
  | "commodity";

const titles: Record<MarketMode, string> = {
  all: "Overview",
  equity: "Forex",
  bist: "BIST",
  forex: "Currencies",
  crypto: "Crypto",
  commodity: "Commodities",
};

const typeFilters: Record<Exclude<MarketMode, "all">, string> = {
  equity: "Equity",
  bist: "Bist",
  forex: "Forex",
  crypto: "Crypto",
  commodity: "Commodity",
};

/** Home trios advance every 30 minutes; prices stay live within the window. */
const HOME_ROTATE_MS = 30 * 60 * 1000;
const HOME_ROTATE_CHECK_MS = 15_000;

type Props = {
  mode: MarketMode;
};

function matchesQuery(quote: Quote, query: string): boolean {
  if (!query) {
    return true;
  }
  const q = query.trim().toLowerCase();
  return (
    quote.symbol.toLowerCase().includes(q) ||
    quote.name.toLowerCase().includes(q)
  );
}

function rotationBucket(now = Date.now()): number {
  return Math.floor(now / HOME_ROTATE_MS);
}

/** Stable trio for a 30m window — wraps through the pool so sets cycle. */
function rotateTrio(quotes: Quote[], bucket: number, take = 3): Quote[] {
  if (quotes.length === 0) {
    return [];
  }

  const sorted = [...quotes].sort((a, b) =>
    a.symbol.localeCompare(b.symbol, "en", { sensitivity: "base" }),
  );
  const count = Math.min(take, sorted.length);
  const start = (bucket * count) % sorted.length;
  const picked: Quote[] = [];
  for (let i = 0; i < count; i++) {
    picked.push(sorted[(start + i) % sorted.length]!);
  }
  return picked;
}

function useHomeRotationBucket(): number {
  const [bucket, setBucket] = useState(() => rotationBucket());

  useEffect(() => {
    const tick = () => {
      setBucket((prev) => {
        const next = rotationBucket();
        return next === prev ? prev : next;
      });
    };
    const id = window.setInterval(tick, HOME_ROTATE_CHECK_MS);
    return () => window.clearInterval(id);
  }, []);

  return bucket;
}

/** mm:ss remaining until the next 30-minute trio rotation. */
function useRotationCountdown(): string {
  const [label, setLabel] = useState("");

  useEffect(() => {
    const tick = () => {
      const now = Date.now();
      const remainingMs = HOME_ROTATE_MS - (now % HOME_ROTATE_MS);
      const totalSeconds = Math.max(0, Math.floor(remainingMs / 1000));
      const mins = Math.floor(totalSeconds / 60);
      const secs = totalSeconds % 60;
      setLabel(`${mins}:${secs.toString().padStart(2, "0")}`);
    };
    tick();
    const id = window.setInterval(tick, 1000);
    return () => window.clearInterval(id);
  }, []);

  return label;
}

function changeTone(pct: number | null): "up" | "down" | "flat" {
  return pct === null || pct === 0 ? "flat" : pct > 0 ? "up" : "down";
}

function QuoteRow({ quote }: { quote: Quote }) {
  const tone = changeTone(quote.changePercent24h);

  return (
    <Link href={`/asset/${quote.symbol}`} className="market-module__row" data-tone={tone}>
      <div className="market-module__id">
        <span className="market-module__sym">{quote.symbol}</span>
        <span className="market-module__name">{quote.name}</span>
      </div>
      <span className="market-module__price">
        {formatPrice(quote.price, quote.quoteCurrency)}
      </span>
      <span className={`market-module__pill market-module__pill--${tone}`}>
        {tone === "up" ? "▲" : tone === "down" ? "▼" : "•"}{" "}
        {formatPercent(quote.changePercent24h)}
      </span>
    </Link>
  );
}

function useClickOutside(onOutside: () => void) {
  const ref = useRef<HTMLDivElement>(null);

  useEffect(() => {
    const handler = (event: MouseEvent) => {
      if (ref.current && !ref.current.contains(event.target as Node)) {
        onOutside();
      }
    };
    document.addEventListener("mousedown", handler);
    return () => document.removeEventListener("mousedown", handler);
  }, [onOutside]);

  return ref;
}

function CustomizePanel() {
  const { visibleHomeSections, toggleHomeSection } = usePreferences();
  const [open, setOpen] = useState(false);
  const ref = useClickOutside(() => setOpen(false));

  return (
    <div className="customize" ref={ref}>
      <button
        type="button"
        className="customize__toggle"
        onClick={() => setOpen((v) => !v)}
        aria-expanded={open}
      >
        Customize
      </button>
      {open ? (
        <div className="customize__panel">
          <p className="customize__panel-title">Show on home</p>
          {HOME_SECTIONS.map((section) => (
            <label key={section.key} className="customize__row">
              <input
                type="checkbox"
                checked={visibleHomeSections[section.key] ?? true}
                onChange={() => toggleHomeSection(section.key)}
              />
              {section.title}
            </label>
          ))}
        </div>
      ) : null}
    </div>
  );
}

export function LiveMarketPage({ mode }: Props) {
  const { quotes, error, loading, softFail, connectionMode } = useLiveQuotes();
  const { watchlist, isHomeSectionVisible } = usePreferences();
  const rotation = useHomeRotationBucket();
  const countdown = useRotationCountdown();
  const [query, setQuery] = useState("");

  const filtered = useMemo(() => {
    const base =
      mode === "all" ? quotes : filterByType(quotes, typeFilters[mode]);
    return base.filter((q) => matchesQuery(q, query));
  }, [mode, quotes, query]);

  const homeSectionQuotes = useMemo(() => {
    return HOME_SECTIONS.filter((section) => isHomeSectionVisible(section.key)).map(
      (section) => ({
        ...section,
        quotes: rotateTrio(filterByType(quotes, section.type), rotation, 3),
      }),
    );
  }, [quotes, rotation, isHomeSectionVisible]);

  const watchlistQuotes = useMemo(() => {
    if (watchlist.length === 0) {
      return [];
    }
    const set = new Set(watchlist);
    return quotes
      .filter((q) => set.has(q.symbol.toUpperCase()))
      .sort((a, b) => a.symbol.localeCompare(b.symbol, "en", { sensitivity: "base" }));
  }, [quotes, watchlist]);

  if (mode === "all") {
    return (
      <>
        <HomeHero />
        <PageShell title="Overview">
          <div id="markets" className="home-markets-anchor" />
          {error ? <p className="error-banner">{error}</p> : null}
          {softFail && !error ? (
            <p className="soft-fail-banner" role="status">
              Showing last good quotes — refresh failed; poll continues.
            </p>
          ) : null}

          <Reveal>
            <HomeNewsCarousel />
          </Reveal>

          {loading && quotes.length === 0 ? (
            <p className="empty">Loading…</p>
          ) : null}

          <div className="market-summary">
            <Reveal className="market-summary__head">
              <h2 className="market-summary__title">Market summary</h2>
              <div className="market-summary__actions">
                <p className="market-summary__meta">
                  <span
                    className={`market-summary__mode market-summary__mode--${connectionMode}`}
                  >
                    {connectionMode === "live"
                      ? "Live"
                      : connectionMode === "reconnecting"
                        ? "Reconnecting"
                        : "Polling"}
                  </span>
                  {" · "}
                  next set in {countdown || "—:—"}
                </p>
                <CustomizePanel />
              </div>
            </Reveal>

            <div className="market-modules">
              {watchlistQuotes.length > 0 ? (
                <Reveal as="section" className="market-module market-module--pinned" index={0}>
                  <div className="market-module__head">
                    <h3 className="market-module__title">My Watchlist</h3>
                  </div>
                  <div className="market-module__rows market-module__rows--scroll">
                    {watchlistQuotes.map((quote) => (
                      <QuoteRow key={quote.symbol} quote={quote} />
                    ))}
                  </div>
                </Reveal>
              ) : null}

              {homeSectionQuotes.map((section, sectionIndex) => {
                const sectionReady = section.quotes.length > 0;
                const isLoadingSection = !sectionReady && (loading || quotes.length > 0);
                const staggerIndex = sectionIndex + (watchlistQuotes.length > 0 ? 1 : 0);

                return (
                  <Reveal as="section" key={section.key} className="market-module" index={staggerIndex}>
                    <div className="market-module__head">
                      <h3 className="market-module__title">{section.title}</h3>
                    </div>

                    {isLoadingSection ? (
                      <div className="market-module__rows">
                        {[0, 1, 2].map((i) => (
                          <div key={i} className="market-module__row market-module__row--skeleton" />
                        ))}
                      </div>
                    ) : (
                      <div className="market-module__rows">
                        {section.quotes.map((quote) => (
                          <QuoteRow key={quote.symbol} quote={quote} />
                        ))}
                      </div>
                    )}

                    <Link href={section.href} className="market-module__foot">
                      See all {section.title}
                      <span aria-hidden>→</span>
                    </Link>
                  </Reveal>
                );
              })}
            </div>
          </div>

          <Reveal>
            <MarketHeatmap quotes={quotes} loading={loading} />
          </Reveal>
        </PageShell>
      </>
    );
  }

  return (
    <PageShell
      title={titles[mode]}
      toolbar={
        <PageSearch
          value={query}
          onChange={setQuery}
          placeholder="Search symbol or name…"
        />
      }
    >
      {error ? <p className="error-banner">{error}</p> : null}
      {softFail && !error ? (
        <p className="soft-fail-banner" role="status">
          Showing last good quotes — refresh failed; poll continues.
        </p>
      ) : null}
      {loading && quotes.length === 0 ? <p className="empty">Loading…</p> : null}

      {!loading || filtered.length > 0 ? (
        <div className="market-summary">
          <Reveal as="section" className="market-module market-module--wide">
            <div className="market-module__head">
              <h3 className="market-module__title">{titles[mode]}</h3>
              <span className="market-module__count">
                {filtered.length} asset{filtered.length === 1 ? "" : "s"}
              </span>
            </div>

            {filtered.length === 0 ? (
              <p className="empty empty--inset">
                {query.trim() ? "No matching prices." : "No quotes yet."}
              </p>
            ) : (
              <div className="market-module__rows market-module__rows--page">
                {filtered.map((quote) => (
                  <QuoteRow key={quote.symbol} quote={quote} />
                ))}
              </div>
            )}
          </Reveal>
        </div>
      ) : null}
    </PageShell>
  );
}
