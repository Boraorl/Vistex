export type Theme = "dark" | "light";

export const THEMES: Theme[] = ["dark", "light"];

export const THEME_STORAGE_KEY = "vistex-theme";

const DEFAULT_THEME: Theme = "dark";

function isTheme(value: unknown): value is Theme {
  return value === "dark" || value === "light";
}

/** Reads the persisted theme choice. Safe to call during SSR (returns default). */
export function loadTheme(): Theme {
  if (typeof window === "undefined") {
    return DEFAULT_THEME;
  }

  try {
    const raw = window.localStorage.getItem(THEME_STORAGE_KEY);
    // Migrate removed "dim" theme to dark.
    if (raw === "dim") {
      return "dark";
    }
    return isTheme(raw) ? raw : DEFAULT_THEME;
  } catch {
    return DEFAULT_THEME;
  }
}

export function saveTheme(theme: Theme): void {
  if (typeof window === "undefined") {
    return;
  }

  try {
    window.localStorage.setItem(THEME_STORAGE_KEY, theme);
  } catch {
    // Storage full or unavailable (private mode) — in-memory state still works this session.
  }
}

/**
 * Inline no-flash script for <head>.
 * Runs before paint and sets `data-theme` from localStorage.
 * SSR always emits `data-theme="dark"` on <html>; this script may change it
 * to "light". That intentional mismatch is allowed via suppressHydrationWarning
 * on <html> — do not remove that attribute or this hydration error returns.
 */
export const THEME_NO_FLASH_SCRIPT = `(function(){try{var t=localStorage.getItem("${THEME_STORAGE_KEY}");if(t==="dim"){t="dark";}if(t!=="light"&&t!=="dark"){t="dark";}document.documentElement.setAttribute("data-theme",t);}catch(e){document.documentElement.setAttribute("data-theme","dark");}})();`;

