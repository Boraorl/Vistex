/** Quote age via provider capability — source → capability → thresholds. */

export type QuoteFreshnessTone = "fresh" | "delayed" | "stale";
export type PriceQuoteCapability = "Realtime" | "NearRealtime" | "Delayed" | "EndOfDay";

export type QuoteFreshness = {
  tone: QuoteFreshnessTone;
  label: string;
  ageMs: number;
  capability: PriceQuoteCapability;
};

type Bands = { freshMs: number; delayedMs: number };

const BANDS: Record<PriceQuoteCapability, Bands> = {
  Realtime: { freshMs: 30_000, delayedMs: 2 * 60_000 },
  NearRealtime: { freshMs: 2 * 60_000, delayedMs: 10 * 60_000 },
  Delayed: { freshMs: 15 * 60_000, delayedMs: 45 * 60_000 },
  EndOfDay: { freshMs: 6 * 60 * 60_000, delayedMs: 24 * 60 * 60_000 },
};

/** Mirror of Application PriceFreshnessPolicy — keep thresholds in sync. */
export function resolveQuoteCapability(
  source?: string | null,
  assetType?: string | null,
): PriceQuoteCapability {
  const s = (source ?? "").trim().toLowerCase();
  if (s.includes("finnhub:ws") || s.endsWith(":ws")) return "Realtime";
  if (s.startsWith("finnhub")) return "NearRealtime";
  if (s.startsWith("coingecko")) return "NearRealtime";
  if (s.startsWith("twelvedata")) return "Delayed";

  const t = (assetType ?? "").toLowerCase();
  if (t === "crypto" || t === "equity" || t === "index") return "NearRealtime";
  return "Delayed";
}

export function getQuoteFreshness(
  quotedAtIso: string | null | undefined,
  nowMs: number = Date.now(),
  source?: string | null,
  assetType?: string | null,
): QuoteFreshness | null {
  if (!quotedAtIso) return null;
  const then = new Date(quotedAtIso).getTime();
  if (Number.isNaN(then)) return null;

  const capability = resolveQuoteCapability(source, assetType);
  const bands = BANDS[capability];
  const ageMs = Math.max(0, nowMs - then);

  let tone: QuoteFreshnessTone;
  if (ageMs <= bands.freshMs) tone = "fresh";
  else if (ageMs <= bands.delayedMs) tone = "delayed";
  else tone = "stale";

  return { tone, label: formatAge(ageMs), ageMs, capability };
}

function formatAge(ageMs: number): string {
  if (ageMs < 60_000) {
    const sec = Math.max(1, Math.round(ageMs / 1000));
    return `${sec}s ago`;
  }
  const min = Math.round(ageMs / 60_000);
  if (min < 60) return `${min}m ago`;
  return `${Math.round(min / 60)}h ago`;
}

export function formatMarketNextChange(
  status: string,
  nextChangeAt: string | null | undefined,
  nowMs: number = Date.now(),
): string | null {
  if (!nextChangeAt) {
    return status === "AlwaysOpen" ? "24/7" : null;
  }
  const when = new Date(nextChangeAt).getTime();
  if (Number.isNaN(when)) return null;
  const delta = when - nowMs;
  const abs = Math.abs(delta);
  const totalMinutes = Math.max(0, Math.round(abs / 60_000));
  const hours = Math.floor(totalMinutes / 60);
  const minutes = totalMinutes % 60;
  const span = hours > 0 ? `${hours}h ${minutes}m` : `${minutes}m`;
  if (status === "Open") return `closes in ${span}`;
  if (status === "Closed") return `opens in ${span}`;
  return span;
}

export function formatFreshnessChip(fresh: QuoteFreshness): string {
  const toneLabel =
    fresh.tone === "fresh" ? "Fresh" : fresh.tone === "delayed" ? "Delayed" : "Stale";
  return `${toneLabel} · ${fresh.label}`;
}

export function reliabilityBand(score: number | null | undefined): "High" | "Medium" | "Low" | null {
  if (typeof score !== "number" || Number.isNaN(score)) return null;
  if (score >= 0.7) return "High";
  if (score >= 0.4) return "Medium";
  return "Low";
}
