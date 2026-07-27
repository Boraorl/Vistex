import { HOME_SECTIONS } from "./homeSections";

const STORAGE_KEY = "vistex:preferences:v1";

/** Reporting currency for the Portfolio page's totals/allocation/P&L. */
export type PortfolioBaseCurrency = "TRY" | "USD" | "EUR";

const PORTFOLIO_BASE_CURRENCIES: readonly PortfolioBaseCurrency[] = ["TRY", "USD", "EUR"];

function isPortfolioBaseCurrency(value: unknown): value is PortfolioBaseCurrency {
  return (
    typeof value === "string" &&
    (PORTFOLIO_BASE_CURRENCIES as readonly string[]).includes(value)
  );
}

export type Preferences = {
  /** Uppercase symbols the user has starred. */
  watchlist: string[];
  /** Home market-module visibility, keyed by HomeSectionKey. Missing key = visible. */
  visibleHomeSections: Record<string, boolean>;
  /** Currency the Portfolio page reports totals/allocation/P&L in. */
  portfolioBaseCurrency: PortfolioBaseCurrency;
};

function defaultPreferences(): Preferences {
  return {
    watchlist: [],
    visibleHomeSections: Object.fromEntries(HOME_SECTIONS.map((s) => [s.key, true])),
    portfolioBaseCurrency: "TRY",
  };
}

export function loadPreferences(): Preferences {
  if (typeof window === "undefined") {
    return defaultPreferences();
  }

  try {
    const raw = window.localStorage.getItem(STORAGE_KEY);
    if (!raw) {
      return defaultPreferences();
    }

    const parsed = JSON.parse(raw) as Partial<Preferences>;
    const defaults = defaultPreferences();

    return {
      watchlist: Array.isArray(parsed.watchlist)
        ? parsed.watchlist.filter((s): s is string => typeof s === "string")
        : defaults.watchlist,
      visibleHomeSections: {
        ...defaults.visibleHomeSections,
        ...(typeof parsed.visibleHomeSections === "object" && parsed.visibleHomeSections !== null
          ? parsed.visibleHomeSections
          : {}),
      },
      portfolioBaseCurrency: isPortfolioBaseCurrency(parsed.portfolioBaseCurrency)
        ? parsed.portfolioBaseCurrency
        : defaults.portfolioBaseCurrency,
    };
  } catch {
    return defaultPreferences();
  }
}

export function savePreferences(prefs: Preferences): void {
  if (typeof window === "undefined") {
    return;
  }

  try {
    window.localStorage.setItem(STORAGE_KEY, JSON.stringify(prefs));
  } catch {
    // Storage full or unavailable (private mode) — in-memory state still works this session.
  }
}
