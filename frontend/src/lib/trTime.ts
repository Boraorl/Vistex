/** Vistex calendar/UI times are always Turkey — no DST since 2016 (UTC+3). */
export const TR_TIME_ZONE = "Europe/Istanbul";
export const TR_UTC_OFFSET = "+03:00";

export function toDate(value: Date | string | number): Date {
  return value instanceof Date ? value : new Date(value);
}

/** `YYYY-MM-DD` in Turkey. */
export function trDayKey(value: Date | string | number): string {
  return toDate(value).toLocaleDateString("en-CA", { timeZone: TR_TIME_ZONE });
}

/** Midnight Turkey for a `YYYY-MM-DD` key, as epoch ms. */
export function trDayStartMs(dayKey: string): number {
  return Date.parse(`${dayKey}T00:00:00${TR_UTC_OFFSET}`);
}

export function formatTrTime(value: Date | string | number): string {
  return toDate(value).toLocaleTimeString("tr-TR", {
    timeZone: TR_TIME_ZONE,
    hour: "2-digit",
    minute: "2-digit",
    hour12: false,
  });
}

export function formatTrDayLabel(value: Date | string | number): string {
  return toDate(value).toLocaleDateString("en-US", {
    timeZone: TR_TIME_ZONE,
    weekday: "long",
    month: "short",
    day: "numeric",
  });
}

export function formatTrTimeWithZone(value: Date | string | number): string {
  return `${formatTrTime(value)} TR`;
}
