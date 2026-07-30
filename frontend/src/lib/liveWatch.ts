export type LiveWatchTarget = {
  kind: "channel" | "video";
  embedUrl: string;
  sourceName: string;
  sourceUrl: string | null;
  videoId: string | null;
  channelId: string | null;
  videoTitle: string | null;
  label: string;
  isLiveNow: boolean | null;
  scheduledStart: string | null;
};

export type BroadcastState = "none" | "available" | "on_air";

export type BroadcastCacheEntry = {
  eventId: string;
  embedUrl: string;
  sourceName: string;
  sourceUrl: string | null;
  videoId: string | null;
  channelId: string | null;
  videoTitle: string | null;
  kind: "channel" | "video";
  lastOnAirAt: number | null;
  /** Last probe result; undefined on older cache entries. */
  isLiveNow?: boolean | null;
  scheduledStartMs?: number | null;
  updatedAt: number;
};

const STORAGE_KEY = "vistex:calendar-broadcast-v2";

/** Soft open: T-90m */
export const BROADCAST_SOFT_OPEN_MS = 90 * 60 * 1000;
/** Soft close candidate: T+3h */
export const BROADCAST_SOFT_CLOSE_MS = 3 * 60 * 60 * 1000;
/** Hard max: T+6h */
export const BROADCAST_HARD_MAX_MS = 6 * 60 * 60 * 1000;
/** Post-end grace: 15m */
export const BROADCAST_POST_END_GRACE_MS = 15 * 60 * 1000;
/** Just released label window */
export const JUST_RELEASED_MS = 15 * 60 * 1000;

export function isBroadcastEligible(title: string, eventType?: string | null): boolean {
  const lower = title.trim().toLowerCase();
  if (!lower) return false;
  if (isDocumentOrDataPrint(lower)) return false;

  const type = (eventType ?? "").trim().toLowerCase();
  if (type === "speech") return true;

  return (
    lower.includes("speaks") ||
    lower.includes("speech") ||
    lower.includes("press conference") ||
    lower.includes("jackson hole") ||
    (lower.includes("fomc") &&
      (lower.includes("press") || lower.includes("speak") || lower.includes("chair")))
  );
}

function isDocumentOrDataPrint(lower: string): boolean {
  if (lower.includes("votes")) return true;
  if (
    lower.includes("monetary policy report") ||
    lower.includes("monetary policy summary")
  ) {
    return true;
  }
  if (lower.includes("monetary policy statement") && !lower.includes("speak")) {
    return true;
  }
  if (lower.includes(" m/m") || lower.includes(" y/y") || lower.includes(" q/q")) {
    return true;
  }
  if (
    lower.includes("bank rate") &&
    !lower.includes("speak") &&
    !lower.includes("press")
  ) {
    return true;
  }
  if (
    lower.includes("interest rate decision") &&
    !lower.includes("speak") &&
    !lower.includes("press")
  ) {
    return true;
  }
  return false;
}

export type EvaluateBroadcastOptions = {
  /** Probe explicitly said not live (not unknown/null). */
  confirmedNotLive?: boolean;
  /** Waiting-room / scheduled stream start (ms). */
  scheduledStartMs?: number | null;
};

export function evaluateBroadcastState(
  whenMs: number,
  nowMs: number,
  isLiveNow: boolean,
  lastOnAirAt: number | null,
  opts?: EvaluateBroadcastOptions,
): BroadcastState {
  if (isLiveNow) return "on_air";
  if (nowMs > whenMs + BROADCAST_HARD_MAX_MS) return "none";

  const scheduledStartMs = opts?.scheduledStartMs ?? null;
  const upcomingSchedule = scheduledStartMs != null && scheduledStartMs > nowMs;

  // Confirmed dead with no upcoming schedule: don't keep Watch open for T+3h.
  if (opts?.confirmedNotLive && !upcomingSchedule) {
    if (lastOnAirAt != null && nowMs - lastOnAirAt <= BROADCAST_POST_END_GRACE_MS) {
      return "available";
    }
    if (nowMs > whenMs + BROADCAST_POST_END_GRACE_MS) {
      return "none";
    }
  }

  const inSoft =
    nowMs >= whenMs - BROADCAST_SOFT_OPEN_MS && nowMs <= whenMs + BROADCAST_SOFT_CLOSE_MS;
  const inGrace =
    lastOnAirAt != null && nowMs - lastOnAirAt <= BROADCAST_POST_END_GRACE_MS;

  if (inSoft || inGrace || upcomingSchedule) return "available";
  return "none";
}

/** Channel `live_stream` embeds with no concrete video show YouTube "unavailable". */
export function canEmbedLiveWatch(watch: LiveWatchTarget): boolean {
  if (watch.isLiveNow === true) return true;
  if (watch.kind === "video" && Boolean(watch.videoId?.trim())) return true;
  return false;
}

export function isJustReleased(whenMs: number, nowMs: number): boolean {
  return nowMs >= whenMs && nowMs - whenMs <= JUST_RELEASED_MS;
}

export function watchLabel(target: LiveWatchTarget): string {
  if (target.kind === "channel") {
    if (target.sourceName.includes("Federal")) return "Watch Fed";
    if (target.sourceName.includes("European")) return "Watch ECB";
    if (target.sourceName.includes("England")) return "Watch BoE";
    return `Watch ${target.sourceName}`;
  }
  return "Watch";
}

export function readBroadcastCache(): Record<string, BroadcastCacheEntry> {
  if (typeof window === "undefined") return {};
  try {
    const raw = window.localStorage.getItem(STORAGE_KEY);
    if (!raw) return {};
    const parsed = JSON.parse(raw) as Record<string, BroadcastCacheEntry>;
    return parsed && typeof parsed === "object" ? parsed : {};
  } catch {
    return {};
  }
}

export function writeBroadcastCacheEntry(entry: BroadcastCacheEntry): void {
  if (typeof window === "undefined") return;
  try {
    const all = readBroadcastCache();
    all[entry.eventId] = entry;
    // Drop stale entries past hard max + 1 day.
    const cutoff = Date.now() - (BROADCAST_HARD_MAX_MS + 24 * 60 * 60 * 1000);
    for (const [id, e] of Object.entries(all)) {
      if (e.updatedAt < cutoff) delete all[id];
    }
    window.localStorage.setItem(STORAGE_KEY, JSON.stringify(all));
  } catch {
    // ignore quota / private mode
  }
}

export function cacheEntryToTarget(entry: BroadcastCacheEntry): LiveWatchTarget {
  const target: LiveWatchTarget = {
    kind: entry.kind,
    embedUrl: entry.embedUrl,
    sourceName: entry.sourceName,
    sourceUrl: entry.sourceUrl,
    videoId: entry.videoId,
    channelId: entry.channelId,
    videoTitle: entry.videoTitle,
    label: "",
    isLiveNow: entry.isLiveNow ?? null,
    scheduledStart:
      entry.scheduledStartMs != null ? new Date(entry.scheduledStartMs).toISOString() : null,
  };
  target.label = watchLabel(target);
  return target;
}

/** Rebuild in-memory broadcast info from localStorage (survives refresh). */
export function cacheEntryToBroadcastInfo(
  entry: BroadcastCacheEntry,
  whenMs: number,
  nowMs: number = Date.now(),
): {
  state: BroadcastState;
  isLiveNow: boolean | null;
  lastOnAirAt: number | null;
  scheduledStartMs: number | null;
  target: LiveWatchTarget;
} {
  const isLiveNow = entry.isLiveNow ?? null;
  const scheduledStartMs = entry.scheduledStartMs ?? null;
  const lastOnAirAt = entry.lastOnAirAt ?? null;
  const state = evaluateBroadcastState(whenMs, nowMs, isLiveNow === true, lastOnAirAt, {
    confirmedNotLive: isLiveNow === false,
    scheduledStartMs,
  });
  return {
    state,
    isLiveNow,
    lastOnAirAt,
    scheduledStartMs,
    target: cacheEntryToTarget(entry),
  };
}
