"use client";

import { useEffect, useMemo, useState } from "react";
import { PageSearch } from "@/components/PageSearch";
import { PageShell } from "@/components/PageShell";
import { Reveal } from "@/components/Reveal";
import { fetchEconomicCalendar } from "@/lib/api";
import type {
  EconomicEvent,
  EconomicEventType,
  EconomicImpact,
  EconomicSurprise,
} from "@/lib/types";

const POLL_MS = 5 * 60 * 1000;
const TICK_MS = 30 * 1000;
const LIVE_WINDOW_MS = 5 * 60 * 1000;
const PREFERRED_CURRENCIES = ["USD", "EUR", "GBP", "JPY", "TRY"] as const;
const IMPACTS: EconomicImpact[] = ["High", "Medium", "Low"];
const EVENT_TYPES: EconomicEventType[] = [
  "Rates",
  "Cpi",
  "Gdp",
  "Pmi",
  "Employment",
  "Housing",
  "Retail",
  "Trade",
  "Consumer",
  "Speech",
  "Energy",
  "Inventory",
  "Crypto",
  "Unknown",
];

type EventStatus = "Upcoming" | "Live" | "Released";

function groupByDay(events: EconomicEvent[]): {
  day: string;
  label: string;
  isToday: boolean;
  events: EconomicEvent[];
}[] {
  const todayKey = new Date().toDateString();
  const groups = new Map<string, EconomicEvent[]>();
  for (const event of events) {
    const date = new Date(event.when);
    const key = date.toDateString();
    const list = groups.get(key) ?? [];
    list.push(event);
    groups.set(key, list);
  }

  return Array.from(groups.entries()).map(([day, dayEvents]) => ({
    day,
    isToday: day === todayKey,
    label: new Date(dayEvents[0]!.when).toLocaleDateString("en-US", {
      weekday: "long",
      month: "short",
      day: "numeric",
    }),
    events: dayEvents,
  }));
}

function normalizeImpact(impact: string): EconomicImpact {
  const lower = impact.trim().toLowerCase();
  if (lower === "high" || lower === "high impact" || lower === "red") return "High";
  if (lower === "medium" || lower === "med" || lower === "orange" || lower === "moderate") {
    return "Medium";
  }
  return "Low";
}

function normalizeEventType(value?: string | null): EconomicEventType {
  if (!value) return "Unknown";
  if (value.toLowerCase() === "other") return "Unknown";
  const match = EVENT_TYPES.find((t) => t.toLowerCase() === value.toLowerCase());
  return match ?? "Unknown";
}

function eventTypeLabel(type: EconomicEventType): string {
  if (type === "Cpi") return "CPI";
  if (type === "Gdp") return "GDP";
  if (type === "Pmi") return "PMI";
  return type;
}

function impactClass(impact: EconomicImpact): string {
  if (impact === "High") return "calendar-impact calendar-impact--high";
  if (impact === "Medium") return "calendar-impact calendar-impact--medium";
  return "calendar-impact calendar-impact--low";
}

function getStatus(whenMs: number, nowMs: number): EventStatus {
  const delta = whenMs - nowMs;
  if (Math.abs(delta) <= LIVE_WINDOW_MS) return "Live";
  if (delta > 0) return "Upcoming";
  return "Released";
}

function formatCountdown(whenMs: number, nowMs: number, status: EventStatus): string {
  const absMs = Math.abs(whenMs - nowMs);
  const totalMinutes = Math.max(0, Math.round(absMs / 60_000));
  const days = Math.floor(totalMinutes / (60 * 24));
  const hours = Math.floor((totalMinutes % (60 * 24)) / 60);
  const minutes = totalMinutes % 60;

  let span: string;
  if (days > 0) {
    span = `${days}d ${hours}h`;
  } else if (hours > 0) {
    span = `${hours}h ${minutes}m`;
  } else {
    span = `${minutes}m`;
  }

  if (status === "Live") return "Live now";
  if (status === "Upcoming") return `Starts in ${span}`;
  return `Released ${span} ago`;
}

function formatUpdatedAgo(updatedAt: number | null, nowMs: number): string | null {
  if (updatedAt == null) return null;
  const minutes = Math.max(0, Math.round((nowMs - updatedAt) / 60_000));
  if (minutes <= 0) return "Updated just now";
  if (minutes === 1) return "Updated 1 minute ago";
  if (minutes < 60) return `Updated ${minutes} minutes ago`;
  const hours = Math.round(minutes / 60);
  return hours === 1 ? "Updated 1 hour ago" : `Updated ${hours} hours ago`;
}

function statusClass(status: EventStatus): string {
  if (status === "Live") return "calendar-status calendar-status--live";
  if (status === "Released") return "calendar-status calendar-status--released";
  return "calendar-status calendar-status--upcoming";
}

function statusLabel(status: EventStatus): string {
  if (status === "Live") return "Live";
  if (status === "Released") return "Released";
  return "Upcoming";
}

function surpriseClass(surprise: EconomicSurprise): string {
  if (surprise === "Beat") return "calendar-surprise calendar-surprise--beat";
  if (surprise === "Miss") return "calendar-surprise calendar-surprise--miss";
  return "calendar-surprise calendar-surprise--inline";
}

function surpriseLabel(surprise: EconomicSurprise): string {
  if (surprise === "Beat") return "Beat forecast";
  if (surprise === "Miss") return "Miss forecast";
  return "Inline";
}

function dayAnchorId(whenIso: string): string {
  const d = new Date(whenIso);
  if (Number.isNaN(d.getTime())) return "day-unknown";
  const y = d.getFullYear();
  const m = String(d.getMonth() + 1).padStart(2, "0");
  const day = String(d.getDate()).padStart(2, "0");
  return `day-${y}-${m}-${day}`;
}

function readHashTarget(): string | null {
  if (typeof window === "undefined") return null;
  const raw = window.location.hash.replace(/^#/, "").trim();
  if (!raw) return null;
  try {
    return decodeURIComponent(raw);
  } catch {
    return raw;
  }
}

export function CalendarPage() {
  const [events, setEvents] = useState<EconomicEvent[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [updatedAt, setUpdatedAt] = useState<number | null>(null);
  const [nowMs, setNowMs] = useState(() => Date.now());
  const [query, setQuery] = useState("");
  const [impactFilter, setImpactFilter] = useState<"" | EconomicImpact>("");
  const [currencyFilter, setCurrencyFilter] = useState("");
  const [typeFilter, setTypeFilter] = useState<"" | EconomicEventType>("");
  const [focusId, setFocusId] = useState<string | null>(null);

  useEffect(() => {
    let cancelled = false;

    const load = async () => {
      try {
        const data = await fetchEconomicCalendar();
        if (!cancelled) {
          setEvents(data);
          setUpdatedAt(Date.now());
          setError(null);
        }
      } catch (err) {
        if (!cancelled) {
          setError(err instanceof Error ? err.message : "Failed to load calendar");
        }
      } finally {
        if (!cancelled) {
          setLoading(false);
        }
      }
    };

    void load();
    const pollId = window.setInterval(load, POLL_MS);
    return () => {
      cancelled = true;
      window.clearInterval(pollId);
    };
  }, []);

  useEffect(() => {
    const tickId = window.setInterval(() => setNowMs(Date.now()), TICK_MS);
    return () => window.clearInterval(tickId);
  }, []);

  // Deep-link: /calendar#event-id or /calendar#day-YYYY-MM-DD
  useEffect(() => {
    const applyHash = () => {
      const target = readHashTarget();
      if (!target) return;
      setFocusId(target);
      // Ensure the target isn't hidden by active filters.
      setQuery("");
      setImpactFilter("");
      setCurrencyFilter("");
      setTypeFilter("");
    };

    applyHash();
    window.addEventListener("hashchange", applyHash);
    return () => window.removeEventListener("hashchange", applyHash);
  }, []);

  useEffect(() => {
    if (!focusId || loading || events.length === 0) {
      return;
    }

    let cancelled = false;
    const tryScroll = (attempt: number) => {
      if (cancelled) return;
      const el = document.getElementById(focusId);
      if (!el) {
        if (attempt < 12) {
          window.setTimeout(() => tryScroll(attempt + 1), 80);
        }
        return;
      }

      el.scrollIntoView({ behavior: "smooth", block: "center" });
      if (focusId.startsWith("day-")) {
        el.classList.add("calendar-day--focus");
        window.setTimeout(() => el.classList.remove("calendar-day--focus"), 2600);
      } else {
        el.classList.add("calendar-row--focus");
        window.setTimeout(() => el.classList.remove("calendar-row--focus"), 2600);
      }
    };

    // Wait a frame so filtered groups have painted.
    const id = window.setTimeout(() => tryScroll(0), 50);
    return () => {
      cancelled = true;
      window.clearTimeout(id);
    };
  }, [focusId, loading, events, query, impactFilter, currencyFilter, typeFilter]);

  const currencies = useMemo(() => {
    const set = new Set(
      events
        .map((e) => e.currency?.trim().toUpperCase())
        .filter((c): c is string => Boolean(c) && c !== "—"),
    );
    const preferred = PREFERRED_CURRENCIES.filter((c) => set.has(c));
    const rest = Array.from(set)
      .filter((c) => !PREFERRED_CURRENCIES.includes(c as (typeof PREFERRED_CURRENCIES)[number]))
      .sort();
    return [...preferred, ...rest];
  }, [events]);

  const filtered = useMemo(() => {
    const q = query.trim().toLowerCase();
    return events.filter((event) => {
      const impact = normalizeImpact(String(event.impact));
      const eventType = normalizeEventType(event.eventType);
      if (impactFilter && impact !== impactFilter) return false;
      if (currencyFilter && event.currency?.toUpperCase() !== currencyFilter) return false;
      if (typeFilter && eventType !== typeFilter) return false;
      if (!q) return true;
      return (
        event.title.toLowerCase().includes(q) ||
        event.currency.toLowerCase().includes(q) ||
        impact.toLowerCase().includes(q) ||
        eventTypeLabel(eventType).toLowerCase().includes(q)
      );
    });
  }, [events, query, impactFilter, currencyFilter, typeFilter]);

  const upcomingHighImpact = useMemo(() => {
    return events
      .filter((e) => normalizeImpact(String(e.impact)) === "High")
      .map((e) => {
        const whenMs = new Date(e.when).getTime();
        const status = getStatus(whenMs, nowMs);
        return { event: e, whenMs, status };
      })
      .filter((x) => x.status === "Upcoming" || x.status === "Live")
      .sort((a, b) => a.whenMs - b.whenMs)
      .slice(0, 6);
  }, [events, nowMs]);

  const groups = useMemo(() => groupByDay(filtered), [filtered]);
  const updatedLabel = formatUpdatedAgo(updatedAt, nowMs);

  return (
    <PageShell
      title="Economic Calendar"
      toolbar={
        <PageSearch
          value={query}
          onChange={setQuery}
          placeholder="Search Fed, CPI, GDP…"
        />
      }
    >
      <div className="calendar-page__meta">
        <p className="calendar-page__intro">
          This week&apos;s macro releases — rate decisions, CPI, employment data, and more.
        </p>
        {updatedLabel ? <p className="calendar-page__updated">{updatedLabel}</p> : null}
      </div>

      {upcomingHighImpact.length > 0 ? (
        <section className="calendar-high-strip" aria-label="Upcoming high impact">
          <h2 className="calendar-high-strip__title">Upcoming High Impact</h2>
          <div className="calendar-high-strip__row">
            {upcomingHighImpact.map(({ event, whenMs, status }) => {
              const type = normalizeEventType(event.eventType);
              return (
                <a
                  key={event.id}
                  href={`#${event.id}`}
                  className="calendar-high-chip"
                  onClick={() => setFocusId(event.id)}
                >
                  <span className="calendar-high-chip__ccy">{event.currency}</span>
                  <span className="calendar-high-chip__type">{eventTypeLabel(type)}</span>
                  <span className="calendar-high-chip__title" title={event.title}>
                    {event.title}
                  </span>
                  <span className="calendar-high-chip__meta">
                    {formatCountdown(whenMs, nowMs, status)}
                  </span>
                  <span className={impactClass("High")}>High</span>
                </a>
              );
            })}
          </div>
        </section>
      ) : null}

      <div className="news-filters" role="group" aria-label="Calendar filters">
        <div className="news-filters__row">
          <span className="news-filters__label">Impact</span>
          <div className="news-filters__chips">
            <button
              type="button"
              className={`heatmap__filter${impactFilter === "" ? " heatmap__filter--active" : ""}`}
              onClick={() => setImpactFilter("")}
            >
              All
            </button>
            {IMPACTS.map((opt) => (
              <button
                key={opt}
                type="button"
                className={`heatmap__filter${impactFilter === opt ? " heatmap__filter--active" : ""}`}
                onClick={() => setImpactFilter(opt)}
              >
                {opt}
              </button>
            ))}
          </div>
        </div>
        <div className="news-filters__row">
          <span className="news-filters__label">Currency</span>
          <div className="news-filters__chips">
            <button
              type="button"
              className={`heatmap__filter${currencyFilter === "" ? " heatmap__filter--active" : ""}`}
              onClick={() => setCurrencyFilter("")}
            >
              All
            </button>
            {currencies.map((ccy) => (
              <button
                key={ccy}
                type="button"
                className={`heatmap__filter${currencyFilter === ccy ? " heatmap__filter--active" : ""}`}
                onClick={() => setCurrencyFilter(ccy)}
              >
                {ccy}
              </button>
            ))}
          </div>
        </div>
        <div className="news-filters__row">
          <span className="news-filters__label">Type</span>
          <div className="news-filters__chips">
            <button
              type="button"
              className={`heatmap__filter${typeFilter === "" ? " heatmap__filter--active" : ""}`}
              onClick={() => setTypeFilter("")}
            >
              All
            </button>
            {EVENT_TYPES.map((opt) => (
              <button
                key={opt}
                type="button"
                className={`heatmap__filter${typeFilter === opt ? " heatmap__filter--active" : ""}`}
                onClick={() => setTypeFilter(opt)}
              >
                {eventTypeLabel(opt)}
              </button>
            ))}
          </div>
        </div>
      </div>

      {error ? <p className="error-banner">{error}</p> : null}
      {loading ? <p className="empty">Loading calendar…</p> : null}

      {!loading && groups.length === 0 && !error ? (
        <p className="empty">No scheduled events this week.</p>
      ) : null}

      {groups.map((group, groupIndex) => {
        const dayId = dayAnchorId(group.events[0]!.when);
        return (
        <Reveal
          as="section"
          key={group.day}
          className={`calendar-day${group.isToday ? " calendar-day--today" : ""}`}
          index={groupIndex}
        >
          <h3 id={dayId} className="calendar-day__title">
            {group.label}
            {group.isToday ? <span className="calendar-day__today-badge">Today</span> : null}
          </h3>
          <div className="table-wrap">
            <table className="quote-table calendar-table">
              <thead>
                <tr>
                  <th>Status</th>
                  <th>Time</th>
                  <th>Ccy</th>
                  <th>Event</th>
                  <th>Type</th>
                  <th>Impact</th>
                  <th className="num">Forecast</th>
                  <th className="num">Previous</th>
                  <th className="num">Actual</th>
                </tr>
              </thead>
              <tbody>
                {group.events.map((event) => {
                  const when = new Date(event.when);
                  const whenMs = when.getTime();
                  const status = getStatus(whenMs, nowMs);
                  const impact = normalizeImpact(String(event.impact));
                  const eventType = normalizeEventType(event.eventType);
                  const surprise = event.surprise as EconomicSurprise | null | undefined;
                  const isFocused = focusId === event.id;
                  return (
                    <tr
                      key={event.id}
                      id={event.id}
                      className={[
                        status === "Released" ? "calendar-row--past" : "",
                        isFocused ? "calendar-row--focus" : "",
                      ]
                        .filter(Boolean)
                        .join(" ") || undefined}
                    >
                      <td>
                        <div className="calendar-status-cell">
                          <span className={statusClass(status)}>{statusLabel(status)}</span>
                          <span className="calendar-countdown">
                            {formatCountdown(whenMs, nowMs, status)}
                          </span>
                        </div>
                      </td>
                      <td className="muted">
                        {when.toLocaleTimeString("en-US", { hour: "2-digit", minute: "2-digit" })}
                      </td>
                      <td className="symbol">{event.currency}</td>
                      <td>
                        <div className="calendar-event-cell">
                          <span>{event.title}</span>
                          {surprise ? (
                            <span className={surpriseClass(surprise)}>
                              {surpriseLabel(surprise)}
                            </span>
                          ) : null}
                        </div>
                      </td>
                      <td>
                        <span className="calendar-type">{eventTypeLabel(eventType)}</span>
                      </td>
                      <td>
                        <span className={impactClass(impact)}>{impact}</span>
                      </td>
                      <td className="num price">{event.forecast ?? "—"}</td>
                      <td className="num price">{event.previous ?? "—"}</td>
                      <td className="num price">{event.actual ?? "—"}</td>
                    </tr>
                  );
                })}
              </tbody>
            </table>
          </div>
        </Reveal>
        );
      })}
    </PageShell>
  );
}
