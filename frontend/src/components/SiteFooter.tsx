"use client";

import Link from "next/link";
import { useMarketConnection } from "@/components/MarketLiveProvider";
import { getApiBaseUrl } from "@/lib/api";

export function SiteFooter() {
  const { mode } = useMarketConnection();
  const healthUrl = `${getApiBaseUrl().replace(/\/$/, "")}/health`;

  return (
    <footer className="site-footer">
      <div className="site-footer__inner">
        <span className="site-footer__brand">Vistex</span>
        <span className="site-footer__sep" aria-hidden>
          ·
        </span>
        <span className="site-footer__meta">
          Market hub:{" "}
          {mode === "live" ? "Live" : mode === "reconnecting" ? "Reconnecting" : "Polling"}
        </span>
        <span className="site-footer__sep" aria-hidden>
          ·
        </span>
        <Link href="/news" className="site-footer__link">
          News feed status
        </Link>
        <span className="site-footer__sep" aria-hidden>
          ·
        </span>
        <a
          className="site-footer__link"
          href={healthUrl}
          target="_blank"
          rel="noopener noreferrer"
        >
          API /health
        </a>
      </div>
    </footer>
  );
}
