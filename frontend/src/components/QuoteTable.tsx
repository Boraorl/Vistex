"use client";

import Link from "next/link";
import { useEffect, useState } from "react";
import { usePreferences } from "@/components/PreferencesProvider";
import { Reveal } from "@/components/Reveal";
import { getQuoteFreshness, formatFreshnessChip } from "@/lib/freshness";
import type { Quote } from "@/lib/types";
import { formatPercent, formatPrice } from "@/lib/format";

type Props = {
  quotes: Quote[];
  emptyMessage?: string;
  loading?: boolean;
};

export function QuoteTable({ quotes, emptyMessage, loading }: Props) {
  const { isWatched, toggleWatch } = usePreferences();
  const [nowMs, setNowMs] = useState(() => Date.now());

  useEffect(() => {
    const id = window.setInterval(() => setNowMs(Date.now()), 15_000);
    return () => window.clearInterval(id);
  }, []);

  if (quotes.length === 0) {
    if (loading || !emptyMessage) {
      return null;
    }
    return <p className="empty">{emptyMessage}</p>;
  }

  return (
    <Reveal className="table-wrap">
      <table className="quote-table">
        <thead>
          <tr>
            <th className="star-col" aria-hidden />
            <th>Symbol</th>
            <th>Asset</th>
            <th className="num">Price</th>
            <th className="num">24h %</th>
            <th className="num">Age</th>
          </tr>
        </thead>
        <tbody>
          {quotes.map((quote) => {
            const pct = quote.changePercent24h;
            const tone =
              pct === null || pct === 0 ? "flat" : pct > 0 ? "up" : "down";
            const watched = isWatched(quote.symbol);
            const fresh = getQuoteFreshness(quote.quotedAt, nowMs, quote.source, quote.type);

            return (
              <tr key={quote.symbol} data-tone={tone}>
                <td className="star-col">
                  <button
                    type="button"
                    className={watched ? "watch-star watch-star--active" : "watch-star"}
                    onClick={() => toggleWatch(quote.symbol)}
                    aria-pressed={watched}
                    aria-label={
                      watched
                        ? `Remove ${quote.symbol} from watchlist`
                        : `Add ${quote.symbol} to watchlist`
                    }
                  >
                    ★
                  </button>
                </td>
                <td className="symbol">
                  <Link href={`/asset/${quote.symbol}`} className="quote-table__link">
                    {quote.symbol}
                  </Link>
                </td>
                <td>{quote.name}</td>
                <td className="num price">
                  {formatPrice(quote.price, quote.quoteCurrency)}
                </td>
                <td className={`num change change--${tone}`}>
                  {formatPercent(pct)}
                </td>
                <td className="num">
                  {fresh ? (
                    <span
                      className={`quote-fresh quote-fresh--${fresh.tone}`}
                      title={`Capability ${fresh.capability}`}
                    >
                      {formatFreshnessChip(fresh)}
                    </span>
                  ) : (
                    "—"
                  )}
                </td>
              </tr>
            );
          })}
        </tbody>
      </table>
    </Reveal>
  );
}
