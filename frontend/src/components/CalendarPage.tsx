"use client";

import { useCallback, useEffect, useMemo, useState } from "react";
import { CalendarLiveWatchModal } from "@/components/CalendarLiveWatchModal";
import { PageSearch } from "@/components/PageSearch";
import { PageShell } from "@/components/PageShell";
import { Reveal } from "@/components/Reveal";
import { SymbolChips } from "@/components/SymbolChips";
import { EmptyState, ErrorState } from "@/components/StatusPanel";
import { fetchCalendarLiveStream, fetchEconomicCalendar } from "@/lib/api";
import {
  BROADCAST_POST_END_GRACE_MS,
  cacheEntryToBroadcastInfo,
  cacheEntryToTarget,
  evaluateBroadcastState,
  isBroadcastEligible,
  readBroadcastCache,
  watchLabel,
  writeBroadcastCacheEntry,
  type BroadcastState,
  type LiveWatchTarget,
} from "@/lib/liveWatch";
import {
  formatTrDayLabel,
  formatTrTime,
  formatTrTimeWithZone,
  trDayKey,
  trDayStartMs,
} from "@/lib/trTime";
import type {
  EconomicEvent,
  EconomicEventType,
  EconomicImpact,
  EconomicSurprise,
} from "@/lib/types";

function broadcastOptsFromKnown(known: {
  isLiveNow: boolean | null;
  scheduledStartMs: number | null;
}) {
  return {
    confirmedNotLive: known.isLiveNow === false,
    scheduledStartMs: known.scheduledStartMs,
  };
}
const POLL_MS = 5 * 60 * 1000;
const TICK_MS = 30 * 1000;
const BROADCAST_PROBE_MS = 75 * 1000;
const MAX_BACKGROUND_PROBES = 3;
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

/** UI phase — keeps Watch rows from looking “finished” while a stream is still open. */
type RowPhase = "upcoming" | "awaiting_stream" | "on_air" | "released";

type BroadcastInfo = {
  state: BroadcastState;
  /** true / false from probe; null when unknown (cache / inconclusive). */
  isLiveNow: boolean | null;
  lastOnAirAt: number | null;
  scheduledStartMs: number | null;
  target: LiveWatchTarget | null;
};

function groupByDay(
  events: EconomicEvent[],
  nowMs: number,
): {
  day: string;
  label: string;
  isToday: boolean;
  isPast: boolean;
  events: EconomicEvent[];
}[] {
  const todayKey = trDayKey(nowMs);
  const todayStart = trDayStartMs(todayKey);
  const groups = new Map<string, EconomicEvent[]>();
  for (const event of events) {
    const key = trDayKey(event.when);
    const list = groups.get(key) ?? [];
    list.push(event);
    groups.set(key, list);
  }

  const mapped = Array.from(groups.entries()).map(([day, dayEvents]) => {
    const dayStart = trDayStartMs(day);
    return {
      day,
      dayStart,
      isToday: day === todayKey,
      isPast: dayStart < todayStart,
      label: formatTrDayLabel(dayEvents[0]!.when),
      events: dayEvents,
    };
  });

  mapped.sort((a, b) => {
    if (a.isPast !== b.isPast) return a.isPast ? 1 : -1;
    return a.dayStart - b.dayStart;
  });

  return mapped.map(({ day, label, isToday, isPast, events: dayEvents }) => ({
    day,
    label,
    isToday,
    isPast,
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

function formatSpan(absMs: number): string {
  const totalMinutes = Math.max(0, Math.round(absMs / 60_000));
  const days = Math.floor(totalMinutes / (60 * 24));
  const hours = Math.floor((totalMinutes % (60 * 24)) / 60);
  const minutes = totalMinutes % 60;
  if (days > 0) return `${days}d ${hours}h`;
  if (hours > 0) return `${hours}h ${minutes}m`;
  return `${Math.max(minutes, 0)}m`;
}

function getRowPhase(
  whenMs: number,
  nowMs: number,
  broadcast: BroadcastState,
  isLiveNow: boolean | null,
  scheduledStartMs: number | null,
): RowPhase {
  if (isLiveNow === true || broadcast === "on_air") return "on_air";

  if (whenMs > nowMs) return "upcoming";

  // Past calendar: only show "Awaiting stream" while we still expect a start
  // (late-start grace, waiting room, or not-yet-probed inside grace).
  if (broadcast === "available") {
    if (scheduledStartMs != null && scheduledStartMs > nowMs) return "awaiting_stream";
    if (isLiveNow === false) return "released";
    // Unknown probe: don't stick on awaiting for the whole T+3h soft window.
    if (nowMs - whenMs > BROADCAST_POST_END_GRACE_MS) return "released";
    return "awaiting_stream";
  }

  return "released";
}

function phaseClass(phase: RowPhase): string {
  if (phase === "on_air") return "calendar-status calendar-status--live";
  if (phase === "awaiting_stream") return "calendar-status calendar-status--awaiting";
  if (phase === "released") return "calendar-status calendar-status--released";
  return "calendar-status calendar-status--upcoming";
}

function phaseLabel(phase: RowPhase): string {
  if (phase === "on_air") return "On air";
  if (phase === "awaiting_stream") return "Awaiting stream";
  if (phase === "released") return "Released";
  return "Upcoming";
}

function formatPhaseCountdown(
  whenMs: number,
  nowMs: number,
  phase: RowPhase,
  scheduledStartMs: number | null,
): string {
  if (phase === "on_air") return "Streaming now";
  if (phase === "awaiting_stream") {
    if (scheduledStartMs != null && scheduledStartMs > nowMs) {
      return `Stream in ${formatSpan(scheduledStartMs - nowMs)}`;
    }
    return `Calendar ${formatTrTime(whenMs)} TR`;
  }
  if (phase === "upcoming") return `Starts in ${formatSpan(whenMs - nowMs)}`;
  return `Released ${formatSpan(nowMs - whenMs)} ago`;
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
  const key = trDayKey(whenIso);
  return Number.isNaN(Date.parse(`${key}T00:00:00+03:00`)) ? "day-unknown" : `day-${key}`;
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

function streamToTarget(
  stream: NonNullable<Awaited<ReturnType<typeof fetchCalendarLiveStream>>>,
): LiveWatchTarget {
  const target: LiveWatchTarget = {
    kind: stream.kind === "channel" ? "channel" : "video",
    embedUrl: stream.embedUrl,
    sourceName: stream.sourceName,
    sourceUrl: stream.sourceUrl,
    videoId: stream.videoId,
    channelId: stream.channelId,
    videoTitle: stream.videoTitle,
    label: "",
    isLiveNow: stream.isLiveNow ?? null,
    scheduledStart: stream.scheduledStart ?? null,
  };
  target.label = watchLabel(target);
  return target;
}

function WatchButton({
  state,
  onClick,
  chip,
}: {
  state: BroadcastState;
  onClick: () => void;
  chip?: boolean;
}) {
  if (state === "none") return null;
  const onAir = state === "on_air";
  return (
    <button
      type="button"
      className={[
        "calendar-watch",
        chip ? "calendar-watch--chip" : "",
        onAir ? "calendar-watch--live" : "calendar-watch--available",
      ]
        .filter(Boolean)
        .join(" ")}
      onClick={onClick}
    >
      {onAir ? "Live · Watch" : "Watch"}
    </button>
  );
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
  const [broadcastById, setBroadcastById] = useState<Record<string, BroadcastInfo>>({});
  const [liveWatch, setLiveWatch] = useState<{
    eventId: string;
    title: string;
    watch: LiveWatchTarget | null;
    loading: boolean;
    error: string | null;
  } | null>(null);

  const upsertBroadcast = useCallback((eventId: string, info: BroadcastInfo) => {
    setBroadcastById((prev) => ({ ...prev, [eventId]: info }));
  }, []);

  const resolveBroadcastForEvent = useCallback(
    async (event: EconomicEvent, opts?: { preferCache?: boolean }): Promise<BroadcastInfo> => {
      const whenMs = new Date(event.when).getTime();
      const cache = readBroadcastCache()[event.id];
      const lastOnAirAt = cache?.lastOnAirAt ?? null;
      const now = Date.now();

      if (opts?.preferCache && cache) {
        const fromCache = cacheEntryToBroadcastInfo(cache, whenMs, now);
        if (fromCache.state !== "none") {
          return fromCache;
        }
      }

      const stream = await fetchCalendarLiveStream(
        event.title,
        event.currency,
        event.eventType ?? undefined,
      );

      if (!stream) {
        if (cache) {
          const fromCache = cacheEntryToBroadcastInfo(cache, whenMs, now);
          if (fromCache.state !== "none") return fromCache;
        }
        return {
          state: "none",
          isLiveNow: null,
          lastOnAirAt,
          scheduledStartMs: null,
          target: null,
        };
      }

      const target = streamToTarget(stream);
      const onAir = stream.isLiveNow === true;
      // Explicit not-live clears sticky lastOnAir (avoids false Live from bad probes).
      const nextLastOnAir =
        stream.isLiveNow === true ? now : stream.isLiveNow === false ? null : lastOnAirAt;
      const scheduledStartMsRaw = stream.scheduledStart
        ? new Date(stream.scheduledStart).getTime()
        : null;
      const scheduledStartMs =
        scheduledStartMsRaw != null && !Number.isNaN(scheduledStartMsRaw)
          ? scheduledStartMsRaw
          : null;
      const state = evaluateBroadcastState(whenMs, now, onAir, nextLastOnAir, {
        confirmedNotLive: stream.isLiveNow === false,
        scheduledStartMs,
      });

      writeBroadcastCacheEntry({
        eventId: event.id,
        embedUrl: target.embedUrl,
        sourceName: target.sourceName,
        sourceUrl: target.sourceUrl,
        videoId: target.videoId,
        channelId: target.channelId,
        videoTitle: target.videoTitle,
        kind: target.kind,
        lastOnAirAt: nextLastOnAir,
        isLiveNow: stream.isLiveNow ?? null,
        scheduledStartMs,
        updatedAt: now,
      });

      return {
        state,
        isLiveNow: stream.isLiveNow ?? null,
        lastOnAirAt: nextLastOnAir,
        scheduledStartMs,
        target,
      };
    },
    [],
  );

  const openLiveWatch = async (event: EconomicEvent) => {
    setLiveWatch({
      eventId: event.id,
      title: event.title,
      watch: broadcastById[event.id]?.target ?? null,
      loading: true,
      error: null,
    });
    try {
      const info = await resolveBroadcastForEvent(event);
      upsertBroadcast(event.id, info);
      if (!info.target) {
        setLiveWatch({
          eventId: event.id,
          title: event.title,
          watch: null,
          loading: false,
          error: "No live stream found.",
        });
        return;
      }
      setLiveWatch({
        eventId: event.id,
        title: event.title,
        watch: info.target,
        loading: false,
        error: null,
      });
    } catch {
      setLiveWatch({
        eventId: event.id,
        title: event.title,
        watch: null,
        loading: false,
        error: "Lookup failed.",
      });
    }
  };

  const getBroadcastState = useCallback(
    (event: EconomicEvent): BroadcastState => {
      if (!isBroadcastEligible(event.title, event.eventType)) return "none";
      const whenMs = new Date(event.when).getTime();
      const known = broadcastById[event.id];
      if (known) {
        return evaluateBroadcastState(
          whenMs,
          nowMs,
          known.isLiveNow === true,
          known.lastOnAirAt,
          broadcastOptsFromKnown(known),
        );
      }
      const cache = readBroadcastCache()[event.id];
      if (cache) {
        return cacheEntryToBroadcastInfo(cache, whenMs, nowMs).state;
      }
      return evaluateBroadcastState(whenMs, nowMs, false, null);
    },
    [broadcastById, nowMs],
  );

  const getRowView = useCallback(
    (event: EconomicEvent) => {
      const whenMs = new Date(event.when).getTime();
      const known =
        broadcastById[event.id] ??
        (() => {
          const cache = readBroadcastCache()[event.id];
          return cache ? cacheEntryToBroadcastInfo(cache, whenMs, nowMs) : null;
        })();
      const broadcast = getBroadcastState(event);
      const scheduledStartMs = known?.scheduledStartMs ?? null;
      const phase = getRowPhase(
        whenMs,
        nowMs,
        broadcast,
        known?.isLiveNow ?? null,
        scheduledStartMs,
      );
      return {
        whenMs,
        broadcast,
        phase,
        countdown: formatPhaseCountdown(whenMs, nowMs, phase, scheduledStartMs),
        // Never dim while Watch is still relevant — looks “finished” otherwise.
        dim: phase === "released" && broadcast === "none",
      };
    },
    [broadcastById, getBroadcastState, nowMs],
  );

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

  // Light background probe for eligible events inside the soft/sticky window.
  useEffect(() => {
    if (loading || events.length === 0) return;

    let cancelled = false;

    const probe = async () => {
      const now = Date.now();
      const candidates = events
        .filter((e) => isBroadcastEligible(e.title, e.eventType))
        .map((e) => {
          const whenMs = new Date(e.when).getTime();
          const cache = readBroadcastCache()[e.id];
          const state = evaluateBroadcastState(whenMs, now, false, cache?.lastOnAirAt ?? null);
          return { e, whenMs, state, high: normalizeImpact(String(e.impact)) === "High" };
        })
        .filter((x) => x.state !== "none")
        .sort((a, b) => {
          if (a.high !== b.high) return a.high ? -1 : 1;
          return Math.abs(a.whenMs - now) - Math.abs(b.whenMs - now);
        })
        .slice(0, MAX_BACKGROUND_PROBES);

      for (const { e } of candidates) {
        if (cancelled) return;
        try {
          const info = await resolveBroadcastForEvent(e);
          if (!cancelled) upsertBroadcast(e.id, info);
        } catch {
          // keep last known
        }
      }
    };

    void probe();
    const id = window.setInterval(probe, BROADCAST_PROBE_MS);
    return () => {
      cancelled = true;
      window.clearInterval(id);
    };
  }, [events, loading, resolveBroadcastForEvent, upsertBroadcast]);

  // While modal is open, re-probe that event so on-air sticks / waiting-room updates.
  useEffect(() => {
    if (!liveWatch?.eventId || liveWatch.loading) return;
    const event = events.find((e) => e.id === liveWatch.eventId);
    if (!event) return;

    let cancelled = false;
    const tick = async () => {
      try {
        const info = await resolveBroadcastForEvent(event);
        if (cancelled) return;
        upsertBroadcast(event.id, info);
        if (info.target) {
          setLiveWatch((prev) =>
            prev && prev.eventId === event.id
              ? { ...prev, watch: info.target, error: null }
              : prev,
          );
        }
      } catch {
        // keep showing last target
      }
    };

    const id = window.setInterval(tick, BROADCAST_PROBE_MS);
    return () => {
      cancelled = true;
      window.clearInterval(id);
    };
  }, [
    liveWatch?.eventId,
    liveWatch?.loading,
    events,
    resolveBroadcastForEvent,
    upsertBroadcast,
  ]);

  useEffect(() => {
    const tickId = window.setInterval(() => setNowMs(Date.now()), TICK_MS);
    return () => window.clearInterval(tickId);
  }, []);

  useEffect(() => {
    const applyHash = () => {
      const target = readHashTarget();
      if (!target) return;
      setFocusId(target);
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
        const known = broadcastById[e.id];
        const broadcast = isBroadcastEligible(e.title, e.eventType)
          ? evaluateBroadcastState(
              whenMs,
              nowMs,
              known?.isLiveNow === true,
              known?.lastOnAirAt ?? readBroadcastCache()[e.id]?.lastOnAirAt ?? null,
              known ? broadcastOptsFromKnown(known) : undefined,
            )
          : ("none" as BroadcastState);
        const phase = getRowPhase(
          whenMs,
          nowMs,
          broadcast,
          known?.isLiveNow ?? null,
          known?.scheduledStartMs ?? null,
        );
        return { event: e, whenMs, phase, broadcast };
      })
      .filter(
        (x) =>
          x.phase === "upcoming" ||
          x.phase === "awaiting_stream" ||
          x.phase === "on_air",
      )
      .sort((a, b) => a.whenMs - b.whenMs)
      .slice(0, 6);
  }, [events, nowMs, broadcastById]);

  const groups = useMemo(() => groupByDay(filtered, nowMs), [filtered, nowMs]);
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
          This week&apos;s macro releases — times shown in Turkey (UTC+3).
        </p>
        {updatedLabel ? <p className="calendar-page__updated">{updatedLabel}</p> : null}
      </div>

      {upcomingHighImpact.length > 0 ? (
        <section className="calendar-high-strip" aria-label="Upcoming high impact">
          <h2 className="calendar-high-strip__title">Upcoming High Impact</h2>
          <div className="calendar-high-strip__row">
            {upcomingHighImpact.map(({ event, whenMs, phase, broadcast }) => {
              const type = normalizeEventType(event.eventType);
              const known = broadcastById[event.id];
              return (
                <div key={event.id} className="calendar-high-chip-wrap">
                  <a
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
                      {formatPhaseCountdown(
                        whenMs,
                        nowMs,
                        phase,
                        known?.scheduledStartMs ?? null,
                      )}
                    </span>
                    <span className={impactClass("High")}>High</span>
                  </a>
                  <WatchButton
                    state={broadcast}
                    chip
                    onClick={() => void openLiveWatch(event)}
                  />
                </div>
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

      {error ? <ErrorState title="Calendar unavailable" message={error} /> : null}
      {loading ? <p className="empty">Loading calendar…</p> : null}

      {!loading && groups.length === 0 && !error ? (
        <EmptyState
          title="No scheduled events this week"
          body="The ForexFactory this-week feed returned an empty list, or the upstream feed is rate-limited. Try again in a few minutes."
        />
      ) : null}

      {groups.map((group, groupIndex) => {
        const dayId = dayAnchorId(group.events[0]!.when);
        return (
          <Reveal
            as="section"
            key={group.day}
            className={[
              "calendar-day",
              group.isToday ? "calendar-day--today" : "",
              group.isPast ? "calendar-day--past" : "",
            ]
              .filter(Boolean)
              .join(" ")}
            index={groupIndex}
          >
            <h3 id={dayId} className="calendar-day__title">
              {group.label}
              {group.isToday ? <span className="calendar-day__today-badge">Today</span> : null}
              {group.isPast ? <span className="calendar-day__past-badge">Earlier</span> : null}
            </h3>
            <div className="table-wrap">
              <table className="quote-table calendar-table">
                <thead>
                  <tr>
                    <th>Status</th>
                    <th>Time (TR)</th>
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
                    const impact = normalizeImpact(String(event.impact));
                    const eventType = normalizeEventType(event.eventType);
                    const surprise = event.surprise as EconomicSurprise | null | undefined;
                    const isFocused = focusId === event.id;
                    const view = getRowView(event);
                    return (
                      <tr
                        key={event.id}
                        id={event.id}
                        className={[
                          view.dim ? "calendar-row--past" : "",
                          isFocused ? "calendar-row--focus" : "",
                        ]
                          .filter(Boolean)
                          .join(" ") || undefined}
                      >
                        <td>
                          <div className="calendar-status-cell">
                            <span className={phaseClass(view.phase)}>
                              {phaseLabel(view.phase)}
                            </span>
                            <span className="calendar-countdown">{view.countdown}</span>
                            <WatchButton
                              state={view.broadcast}
                              onClick={() => void openLiveWatch(event)}
                            />
                          </div>
                        </td>
                        <td className="muted" title="Turkey time (UTC+3)">
                          {formatTrTimeWithZone(event.when)}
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
                            {event.affectedSymbols && event.affectedSymbols.length > 0 ? (
                              <SymbolChips
                                symbols={event.affectedSymbols}
                                limit={4}
                                className="calendar-event-cell__symbols"
                              />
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

      <CalendarLiveWatchModal
        open={liveWatch != null}
        title={liveWatch?.title ?? ""}
        watch={liveWatch?.watch ?? null}
        loading={liveWatch?.loading ?? false}
        error={liveWatch?.error ?? null}
        onClose={() => setLiveWatch(null)}
      />
    </PageShell>
  );
}
