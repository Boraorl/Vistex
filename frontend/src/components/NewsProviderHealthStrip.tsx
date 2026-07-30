"use client";

import { useEffect, useState } from "react";
import { fetchNewsProviderHealth } from "@/lib/api";
import { formatRelativeTime } from "@/lib/format";
import type { NewsProviderHealth } from "@/lib/types";

function statusTone(status: string): string {
  const s = status.trim().toLowerCase();
  if (s === "ok") return "ok";
  if (s === "degraded") return "degraded";
  if (s === "down") return "down";
  return "unknown";
}

export function NewsProviderHealthStrip() {
  const [rows, setRows] = useState<NewsProviderHealth[]>([]);
  const [error, setError] = useState<string | null>(null);
  const [open, setOpen] = useState(false);

  useEffect(() => {
    const controller = new AbortController();
    void fetchNewsProviderHealth({ signal: controller.signal })
      .then((data) => {
        if (!controller.signal.aborted) {
          setRows(data);
          setError(null);
        }
      })
      .catch((err) => {
        if (!controller.signal.aborted) {
          setError(err instanceof Error ? err.message : "Health unavailable");
        }
      });
    return () => controller.abort();
  }, []);

  const downCount = rows.filter((r) => statusTone(r.status) === "down").length;
  const degradedCount = rows.filter((r) => statusTone(r.status) === "degraded").length;
  const summary =
    rows.length === 0 && !error
      ? "Checking feeds…"
      : error
        ? "Feed health unavailable"
        : downCount > 0
          ? `${downCount} feed${downCount === 1 ? "" : "s"} down`
          : degradedCount > 0
            ? `${degradedCount} degraded`
            : `${rows.length} feeds ok`;

  return (
    <section className="provider-health" aria-label="News feed health">
      <button
        type="button"
        className="provider-health__toggle"
        aria-expanded={open}
        onClick={() => setOpen((v) => !v)}
      >
        <span className="provider-health__label">Feed status</span>
        <span
          className={`provider-health__summary provider-health__summary--${
            downCount > 0 ? "down" : degradedCount > 0 ? "degraded" : error ? "unknown" : "ok"
          }`}
        >
          {summary}
        </span>
        <span className="provider-health__chevron" aria-hidden>
          {open ? "▴" : "▾"}
        </span>
      </button>

      {open ? (
        <div className="provider-health__panel">
          {error ? <p className="provider-health__error">{error}</p> : null}
          {rows.length === 0 && !error ? (
            <p className="provider-health__empty">No provider health rows yet.</p>
          ) : null}
          <ul className="provider-health__list">
            {rows.map((row) => {
              const tone = statusTone(row.status);
              return (
                <li key={row.providerName} className="provider-health__row">
                  <span className={`provider-health__pill provider-health__pill--${tone}`}>
                    {row.status || "Unknown"}
                  </span>
                  <span className="provider-health__name">{row.providerName}</span>
                  <span className="provider-health__meta">
                    {row.lastSuccessAt
                      ? `ok ${formatRelativeTime(row.lastSuccessAt)}`
                      : "no success yet"}
                    {row.lastLatencyMs > 0 ? ` · ${row.lastLatencyMs}ms` : ""}
                    {row.consecutiveFailures > 0
                      ? ` · ${row.consecutiveFailures} fail streak`
                      : ""}
                  </span>
                  {row.lastError ? (
                    <span className="provider-health__err" title={row.lastError}>
                      {row.lastError}
                    </span>
                  ) : null}
                </li>
              );
            })}
          </ul>
        </div>
      ) : null}
    </section>
  );
}
