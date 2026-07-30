"use client";

import Link from "next/link";
import { useMemo } from "react";
import { VistexLogo } from "@/components/VistexLogo";
import { useLiveQuotes } from "@/hooks/useLiveQuotes";
import { formatPercent, formatPrice } from "@/lib/format";
import type { Quote } from "@/lib/types";

function pickTicker(quotes: Quote[], take = 18): Quote[] {
  if (quotes.length === 0) {
    return [];
  }

  const preferred = ["BTC", "ETH", "AAPL", "NVDA", "TSLA", "USDTRY", "EURTRY", "THYAO", "GOLD"];
  const bySymbol = new Map(quotes.map((q) => [q.symbol.toUpperCase(), q]));
  const picked: Quote[] = [];

  for (const symbol of preferred) {
    const hit = bySymbol.get(symbol);
    if (hit) {
      picked.push(hit);
    }
  }

  for (const quote of quotes) {
    if (picked.length >= take) {
      break;
    }
    if (!picked.some((p) => p.symbol === quote.symbol)) {
      picked.push(quote);
    }
  }

  return picked.slice(0, take);
}

export function HomeHero() {
  const { quotes } = useLiveQuotes();
  const ticker = useMemo(() => pickTicker(quotes), [quotes]);
  const loop = ticker.length > 0 ? [...ticker, ...ticker] : [];

  return (
    <section className="home-hero" aria-label="Vistex">
      <div className="home-hero__media" aria-hidden>
        <div className="home-hero__image" />
        <div className="home-hero__veil" />
        <div className="home-hero__grain" />
      </div>

      <div className="home-hero__content">
        <div className="home-hero__brand">
          <VistexLogo size={52} />
        </div>
        <h1 className="home-hero__title">
          See first
          <span className="home-hero__title-break">Then move.</span>
        </h1>
        <p className="home-hero__lede">
          Live markets and headlines in one place — research before you trade.
        </p>
        <div className="home-hero__actions">
          <a href="#markets" className="home-hero__cta">
            Enter markets
          </a>
          <Link href="/news" className="home-hero__ghost">
            Read news
          </Link>
        </div>
      </div>

      {loop.length > 0 ? (
        <div className="home-hero__ticker" aria-label="Live prices">
          <div className="home-hero__ticker-track">
            {loop.map((quote, index) => {
              const pct = quote.changePercent24h;
              const tone =
                pct === null || pct === 0 ? "flat" : pct > 0 ? "up" : "down";
              return (
                <Link
                  key={`${quote.symbol}-${index}`}
                  href={`/asset/${encodeURIComponent(quote.symbol)}`}
                  className="home-hero__tick"
                >
                  <strong>{quote.symbol}</strong>
                  <span>{formatPrice(quote.price, quote.quoteCurrency)}</span>
                  <span className={`change--${tone}`}>{formatPercent(pct)}</span>
                </Link>
              );
            })}
          </div>
        </div>
      ) : null}

      <a href="#markets" className="home-hero__scroll" aria-label="Scroll to markets">
        <span />
      </a>
    </section>
  );
}
