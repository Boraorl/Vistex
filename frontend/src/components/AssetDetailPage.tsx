"use client";

import Link from "next/link";
import { useEffect, useMemo, useState } from "react";
import { AssetPriceChartCard } from "@/components/AssetPriceChartCard";
import { PageShell } from "@/components/PageShell";
import { usePreferences } from "@/components/PreferencesProvider";
import { Reveal } from "@/components/Reveal";
import { useLiveQuotes } from "@/hooks/useLiveQuotes";
import { fetchAssetProfile, fetchAssetIntelligence, fetchNews, fetchNewsImpact, fetchRelatedCalendar } from "@/lib/api";
import { formatPercent, formatPrice, formatRelativeTime } from "@/lib/format";
import { formatMarketNextChange, formatFreshnessChip, getQuoteFreshness } from "@/lib/freshness";
import { prefetchNewsDetail } from "@/lib/newsDetailCache";
import type {
  AssetIntelligence,
  AssetProfile,
  EconomicEvent,
  EconomicEventType,
  NewsArticle,
} from "@/lib/types";

type Props = {
  symbol: string;
};

/** Where "see more of this asset class" should point — matches the nav labels. */
const MARKET_HREF_BY_TYPE: Record<string, string> = {
  equity: "/forex", // legacy label: this nav shows US equities, see README
  bist: "/bist",
  forex: "/currencies",
  crypto: "/crypto",
  commodity: "/commodities",
};

const TYPE_LABEL: Record<string, string> = {
  equity: "US Equity",
  bist: "BIST",
  forex: "FX",
  crypto: "Crypto",
  commodity: "Commodity",
};

function formatMarketCap(value: number | null | undefined): string | null {
  if (!value || value <= 0) {
    return null;
  }
  if (value >= 1_000_000_000_000) {
    return `$${(value / 1_000_000_000_000).toFixed(2)}T`;
  }
  if (value >= 1_000_000_000) {
    return `$${(value / 1_000_000_000).toFixed(2)}B`;
  }
  if (value >= 1_000_000) {
    return `$${(value / 1_000_000).toFixed(1)}M`;
  }
  return `$${value.toLocaleString("en-US")}`;
}

function formatCalendarCountdown(whenIso: string, nowMs: number): string {
  const whenMs = new Date(whenIso).getTime();
  const delta = whenMs - nowMs;
  const abs = Math.abs(delta);
  const totalMinutes = Math.max(0, Math.round(abs / 60_000));
  const hours = Math.floor(totalMinutes / 60);
  const minutes = totalMinutes % 60;
  if (delta > 0) {
    return hours > 0 ? `in ${hours}h ${minutes}m` : `in ${minutes}m`;
  }
  return hours > 0 ? `${hours}h ${minutes}m ago` : `${minutes}m ago`;
}

function relatedEventTypeLabel(value?: string | null): string {
  if (!value) return "Unknown";
  if (value.toLowerCase() === "other") return "Unknown";
  const type = value as EconomicEventType;
  if (type === "Cpi") return "CPI";
  if (type === "Gdp") return "GDP";
  if (type === "Pmi") return "PMI";
  return value;
}

function impactClass(impact: string): string {
  const lower = impact.toLowerCase();
  if (lower === "high") return "calendar-impact calendar-impact--high";
  if (lower === "medium") return "calendar-impact calendar-impact--medium";
  return "calendar-impact calendar-impact--low";
}

export function AssetDetailPage({ symbol }: Props) {
  const { quotes, loading: quotesLoading } = useLiveQuotes();
  const { isWatched, toggleWatch } = usePreferences();

  const [profile, setProfile] = useState<AssetProfile | null>(null);
  const [intel, setIntel] = useState<AssetIntelligence | null>(null);
  const [relatedNews, setRelatedNews] = useState<NewsArticle[]>([]);
  const [newsCount24h, setNewsCount24h] = useState<number | null>(null);
  const [relatedCalendar, setRelatedCalendar] = useState<EconomicEvent[]>([]);
  const [nowMs, setNowMs] = useState(() => Date.now());

  const quote = useMemo(
    () => quotes.find((q) => q.symbol.toUpperCase() === symbol.toUpperCase()),
    [quotes, symbol],
  );

  const type = quote?.type.toLowerCase() ?? "";
  const isEquity = type === "equity";
  const showMacroCalendar = type === "forex" || type === "crypto" || type === "commodity";

  useEffect(() => {
    const id = window.setInterval(() => setNowMs(Date.now()), 30_000);
    return () => window.clearInterval(id);
  }, []);

  useEffect(() => {
    let cancelled = false;
    void fetchAssetIntelligence(symbol)
      .then((data) => {
        if (!cancelled) setIntel(data);
      })
      .catch(() => {
        if (!cancelled) setIntel(null);
      });
    return () => {
      cancelled = true;
    };
  }, [symbol]);

  useEffect(() => {
    if (!isEquity) {
      setProfile(null);
      return;
    }
    let cancelled = false;
    void fetchAssetProfile(symbol)
      .then((data) => {
        if (!cancelled) {
          setProfile(data);
        }
      })
      .catch(() => {
        if (!cancelled) {
          setProfile(null);
        }
      });
    return () => {
      cancelled = true;
    };
  }, [symbol, isEquity]);

  useEffect(() => {
    let cancelled = false;
    const sym = symbol.toUpperCase();
    void (async () => {
      try {
        const [news, impact] = await Promise.all([
          fetchNews(8, undefined, sym),
          fetchNewsImpact(24, 50),
        ]);
        if (cancelled) {
          return;
        }
        setRelatedNews(news);
        const hit = impact.find((i) => i.symbol.toUpperCase() === sym);
        setNewsCount24h(hit?.articleCount ?? news.length);
      } catch {
        if (!cancelled) {
          setRelatedNews([]);
          setNewsCount24h(null);
        }
      }
    })();
    return () => {
      cancelled = true;
    };
  }, [symbol]);

  useEffect(() => {
    if (!showMacroCalendar) {
      setRelatedCalendar([]);
      return;
    }

    let cancelled = false;
    void fetchRelatedCalendar(symbol)
      .then((events) => {
        if (!cancelled) setRelatedCalendar(events);
      })
      .catch(() => {
        if (!cancelled) setRelatedCalendar([]);
      });

    return () => {
      cancelled = true;
    };
  }, [showMacroCalendar, symbol]);

  if (!quote) {
    return (
      <PageShell title={symbol.toUpperCase()}>
        {quotesLoading ? (
          <p className="empty">Loading…</p>
        ) : (
          <div className="asset-missing">
            <p className="empty">
              We couldn&apos;t find a live quote for <strong>{symbol.toUpperCase()}</strong>.
            </p>
            <Link href="/" className="asset-detail__back">
              ← Back to markets
            </Link>
          </div>
        )}
      </PageShell>
    );
  }

  const pct = quote.changePercent24h;
  const tone = pct === null || pct === 0 ? "flat" : pct > 0 ? "up" : "down";
  const watched = isWatched(quote.symbol);
  const marketHref = MARKET_HREF_BY_TYPE[type] ?? "/";
  const marketCap = formatMarketCap(profile?.marketCapUsd);
  const fresh = getQuoteFreshness(quote.quotedAt, nowMs, quote.source, quote.type);
  const marketHint = intel
    ? formatMarketNextChange(intel.market.status, intel.market.nextChangeAt, nowMs)
    : null;
  const coverage = intel?.newsCoverage24h ?? newsCount24h;

  return (
    <PageShell title={quote.symbol}>
      <Link href={marketHref} className="asset-detail__back">
        ← {TYPE_LABEL[type] ?? "Markets"}
      </Link>

      <Reveal className="asset-detail__head">
        <div className="asset-detail__id">
          <div className="asset-detail__title-row">
            <h2 className="asset-detail__symbol">{quote.symbol}</h2>
            <span className="asset-detail__type-badge">{TYPE_LABEL[type] ?? quote.type}</span>
            <button
              type="button"
              className={watched ? "watch-star watch-star--active" : "watch-star"}
              onClick={() => toggleWatch(quote.symbol)}
              aria-pressed={watched}
              aria-label={watched ? `Remove ${quote.symbol} from watchlist` : `Add ${quote.symbol} to watchlist`}
            >
              ★
            </button>
          </div>
          <p className="asset-detail__name">{quote.name}</p>
          <div className="asset-detail__chips">
            {fresh ? (
              <span className={`quote-fresh quote-fresh--${fresh.tone}`}>
                {formatFreshnessChip(fresh)}
              </span>
            ) : null}
            {intel ? (
              <span className="asset-detail__chip">
                {intel.market.venue} · {intel.market.status}
                {marketHint ? ` · ${marketHint}` : ""}
              </span>
            ) : null}
            {typeof intel?.portfolioWeightPercent === "number" ? (
              <Link href="/portfolio" className="asset-detail__chip asset-detail__chip--link">
                Portfolio {intel.portfolioWeightPercent.toFixed(1)}%
              </Link>
            ) : null}
            {intel && intel.newsCoverage24h > 0 ? (
              <Link
                href={`/news?symbol=${encodeURIComponent(quote.symbol)}`}
                className="asset-detail__chip asset-detail__chip--link"
              >
                {intel.newsCoverage24h} stor{intel.newsCoverage24h === 1 ? "y" : "ies"} · 24h
              </Link>
            ) : null}
            {intel && intel.highImportanceCount24h > 0 ? (
              <Link
                href={`/news?symbol=${encodeURIComponent(quote.symbol)}`}
                className="asset-detail__chip asset-detail__chip--link"
              >
                High stories {intel.highImportanceCount24h}
              </Link>
            ) : null}
            {intel?.nextCalendarEvent ? (
              <Link
                href={`/calendar#${encodeURIComponent(intel.nextCalendarEvent.id)}`}
                className="asset-detail__chip asset-detail__chip--link"
                title={intel.nextCalendarEvent.title}
              >
                Next · {intel.nextCalendarEvent.currency} ·{" "}
                {formatCalendarCountdown(intel.nextCalendarEvent.when, nowMs)}
              </Link>
            ) : null}
            {intel?.latestHighImportance ? (
              <Link
                href={`/news/${intel.latestHighImportance.id}`}
                className="asset-detail__chip asset-detail__chip--link"
                title={intel.latestHighImportance.title}
              >
                Latest high · {formatRelativeTime(intel.latestHighImportance.publishedAt)}
              </Link>
            ) : null}
          </div>
          {intel?.latestHighImportance ? (
            <p className="asset-detail__intel-story">{intel.latestHighImportance.title}</p>
          ) : null}
        </div>

        <div className="asset-detail__price-block">
          <span className="asset-detail__price">{formatPrice(quote.price, quote.quoteCurrency)}</span>
          <span className={`asset-detail__change asset-detail__change--${tone}`}>
            {tone === "up" ? "▲" : tone === "down" ? "▼" : "•"} {formatPercent(pct)}
          </span>
          <Link href={`/portfolio?add=${encodeURIComponent(quote.symbol)}`} className="asset-detail__add-btn">
            + Add to Portfolio
          </Link>
        </div>
      </Reveal>

      <Reveal as="section" className="asset-detail__section">
        <h3 className="asset-detail__section-title">Price chart</h3>
        <AssetPriceChartCard
          target={{ symbol: quote.symbol, name: quote.name, quoteCurrency: quote.quoteCurrency }}
        />
      </Reveal>

      {isEquity && profile ? (
        <Reveal as="section" className="asset-detail__section">
          <h3 className="asset-detail__section-title">Fundamentals</h3>
          <div className="asset-detail__fundamentals">
            {profile.logoUrl ? (
              // eslint-disable-next-line @next/next/no-img-element
              <img src={profile.logoUrl} alt="" className="asset-detail__logo" />
            ) : null}
            <div className="asset-detail__fundamentals-grid">
              {profile.industry ? (
                <div>
                  <span className="asset-detail__fact-label">Industry</span>
                  <span className="asset-detail__fact-value">{profile.industry}</span>
                </div>
              ) : null}
              {profile.exchange ? (
                <div>
                  <span className="asset-detail__fact-label">Exchange</span>
                  <span className="asset-detail__fact-value">{profile.exchange}</span>
                </div>
              ) : null}
              {profile.country ? (
                <div>
                  <span className="asset-detail__fact-label">Country</span>
                  <span className="asset-detail__fact-value">{profile.country}</span>
                </div>
              ) : null}
              {marketCap ? (
                <div>
                  <span className="asset-detail__fact-label">Market cap</span>
                  <span className="asset-detail__fact-value">{marketCap}</span>
                </div>
              ) : null}
              {profile.ipo ? (
                <div>
                  <span className="asset-detail__fact-label">IPO</span>
                  <span className="asset-detail__fact-value">{profile.ipo}</span>
                </div>
              ) : null}
              {profile.webUrl ? (
                <div>
                  <span className="asset-detail__fact-label">Website</span>
                  <a
                    href={profile.webUrl}
                    target="_blank"
                    rel="noopener noreferrer"
                    className="asset-detail__fact-value asset-detail__fact-link"
                  >
                    {profile.webUrl.replace(/^https?:\/\//, "")}
                  </a>
                </div>
              ) : null}
            </div>
          </div>
          <p className="asset-detail__attribution">Fundamentals lite via Finnhub.</p>
        </Reveal>
      ) : null}

      <Reveal as="section" className="asset-detail__section">
        <h3 className="asset-detail__section-title">
          Related coverage
          {coverage != null && coverage > 0 ? (
            <span className="asset-detail__news-badge">{coverage} active</span>
          ) : null}
          <Link
            href={`/news?symbol=${encodeURIComponent(quote.symbol)}`}
            className="asset-detail__section-link"
          >
            See all
          </Link>
        </h3>
        {relatedNews.length === 0 ? (
          <p className="empty empty--inset">No related headlines right now.</p>
        ) : (
          <ul className="asset-detail__news">
            {relatedNews.map((article) => (
              <li key={article.id}>
                <Link
                  href={`/news/${article.id}`}
                  className="asset-detail__news-item"
                  onPointerEnter={() => prefetchNewsDetail(article.id)}
                  onFocus={() => prefetchNewsDetail(article.id)}
                >
                  <span className="asset-detail__news-title">{article.title}</span>
                  <span className="asset-detail__news-meta">
                    {article.source} · {formatRelativeTime(article.publishedAt)}
                  </span>
                </Link>
              </li>
            ))}
          </ul>
        )}
      </Reveal>

      {showMacroCalendar ? (
        <Reveal as="section" className="asset-detail__section">
          <h3 className="asset-detail__section-title">
            Related events
            <Link href="/calendar" className="asset-detail__section-link">
              Open calendar
            </Link>
          </h3>
          <p className="asset-detail__section-hint">
            Ranked by relevance for this asset — not a full calendar copy.
          </p>
          {relatedCalendar.length === 0 ? (
            <p className="empty empty--inset">No related upcoming events this week.</p>
          ) : (
            <ul className="asset-detail__calendar">
              {relatedCalendar.map((event) => (
                <li key={event.id}>
                  <Link
                    href={`/calendar#${event.id}`}
                    className="asset-detail__calendar-item"
                  >
                    <span className="asset-detail__calendar-top">
                      <span className="symbol">{event.currency}</span>
                      <span className="asset-detail__calendar-when">
                        {formatCalendarCountdown(event.when, nowMs)}
                      </span>
                      <span className={impactClass(String(event.impact))}>
                        {String(event.impact)}
                      </span>
                      <span className="asset-detail__calendar-type">
                        {relatedEventTypeLabel(event.eventType)}
                      </span>
                      {typeof event.relevance === "number" ? (
                        <span className="asset-detail__calendar-relevance">
                          {event.relevance}
                        </span>
                      ) : null}
                    </span>
                    <span className="asset-detail__calendar-title">{event.title}</span>
                  </Link>
                </li>
              ))}
            </ul>
          )}
        </Reveal>
      ) : null}
    </PageShell>
  );
}
