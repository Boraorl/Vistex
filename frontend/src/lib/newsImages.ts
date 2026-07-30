/** Shared client-side checks / CDN thumb upgrades for news images. */
export function resolveNewsImageUrl(url?: string | null): string | null {
  if (!url) {
    return null;
  }

  const value = url.trim();
  if (!value) {
    return null;
  }

  const lower = value.toLowerCase();
  if (
    lower.includes("world_news") ||
    lower.includes("no_image") ||
    lower.includes("placeholder") ||
    lower.includes("default-news") ||
    lower.includes("_108x81") ||
    lower.includes("_100x75") ||
    lower.includes("_80x60")
  ) {
    return null;
  }

  // Dünya embeds Cw160h90 in RSS; the CDN also serves Cw1280h720 for the same path.
  return value.replace(/\/Cw160h90/gi, "/Cw1280h720");
}
