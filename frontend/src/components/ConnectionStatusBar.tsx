"use client";

import { useEffect, useState } from "react";
import { useMarketConnection } from "@/components/MarketLiveProvider";
import type { MarketConnectionMode } from "@/lib/marketHub";

function modeLabel(mode: MarketConnectionMode): string {
  if (mode === "live") return "Live";
  if (mode === "reconnecting") return "Reconnecting";
  if (mode === "offline") return "Offline";
  return "Polling";
}

function formatUpdatedAgo(updatedAt: number | null, nowMs: number): string | null {
  if (updatedAt == null) return null;
  const sec = Math.max(0, Math.round((nowMs - updatedAt) / 1000));
  if (sec < 5) return "just now";
  if (sec < 60) return `${sec}s ago`;
  const min = Math.round(sec / 60);
  return min === 1 ? "1m ago" : `${min}m ago`;
}

/** Sticky strip under the nav: hub transport mode + soft-fail honesty. */
export function ConnectionStatusBar() {
  const { mode, quotesSoftFail, quotesUpdatedAt, newsSoftFail } = useMarketConnection();
  const [nowMs, setNowMs] = useState(() => Date.now());

  useEffect(() => {
    const id = window.setInterval(() => setNowMs(Date.now()), 5_000);
    return () => window.clearInterval(id);
  }, []);

  const updated = formatUpdatedAgo(quotesUpdatedAt, nowMs);
  const soft = quotesSoftFail || newsSoftFail;

  return (
    <div className="connection-status" role="status" aria-live="polite">
      <div className="connection-status__inner">
        <span className={`connection-status__mode connection-status__mode--${mode}`}>
          <span className="connection-status__dot" aria-hidden />
          {modeLabel(mode)}
        </span>
        {mode === "polling" ? (
          <span className="connection-status__hint">HTTP · 5s quotes</span>
        ) : null}
        {mode === "reconnecting" ? (
          <span className="connection-status__hint">Hub retrying · poll continues</span>
        ) : null}
        {mode === "live" ? (
          <span className="connection-status__hint">SignalR + poll</span>
        ) : null}
        {updated ? (
          <span className="connection-status__meta">Marks {updated}</span>
        ) : null}
        {soft ? (
          <span className="connection-status__soft">
            Showing last good data
            {newsSoftFail && !quotesSoftFail ? " (news)" : ""}
            {quotesSoftFail ? " (quotes)" : ""}
          </span>
        ) : null}
      </div>
    </div>
  );
}
