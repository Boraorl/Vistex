"use client";

import {
  createContext,
  useCallback,
  useContext,
  useEffect,
  useMemo,
  useState,
  type ReactNode,
} from "react";
import {
  loadPreferences,
  savePreferences,
  type Preferences,
  type PortfolioBaseCurrency,
} from "@/lib/preferences";

type PreferencesValue = {
  watchlist: string[];
  isWatched: (symbol: string) => boolean;
  toggleWatch: (symbol: string) => void;
  visibleHomeSections: Record<string, boolean>;
  isHomeSectionVisible: (key: string) => boolean;
  toggleHomeSection: (key: string) => void;
  portfolioBaseCurrency: PortfolioBaseCurrency;
  setPortfolioBaseCurrency: (currency: PortfolioBaseCurrency) => void;
};

const PreferencesContext = createContext<PreferencesValue | null>(null);

export function PreferencesProvider({ children }: { children: ReactNode }) {
  const [prefs, setPrefs] = useState<Preferences>(() => loadPreferences());
  const [hydrated, setHydrated] = useState(false);

  // Server-rendered default may differ from what's in localStorage — reconcile after mount.
  useEffect(() => {
    setPrefs(loadPreferences());
    setHydrated(true);
  }, []);

  useEffect(() => {
    if (!hydrated) {
      return;
    }
    savePreferences(prefs);
  }, [prefs, hydrated]);

  const toggleWatch = useCallback((symbol: string) => {
    const key = symbol.toUpperCase();
    setPrefs((prev) => {
      const has = prev.watchlist.includes(key);
      return {
        ...prev,
        watchlist: has
          ? prev.watchlist.filter((s) => s !== key)
          : [...prev.watchlist, key],
      };
    });
  }, []);

  const toggleHomeSection = useCallback((sectionKey: string) => {
    setPrefs((prev) => ({
      ...prev,
      visibleHomeSections: {
        ...prev.visibleHomeSections,
        [sectionKey]: !(prev.visibleHomeSections[sectionKey] ?? true),
      },
    }));
  }, []);

  const setPortfolioBaseCurrency = useCallback((currency: PortfolioBaseCurrency) => {
    setPrefs((prev) => ({
      ...prev,
      portfolioBaseCurrency: currency,
    }));
  }, []);

  const value = useMemo<PreferencesValue>(
    () => ({
      watchlist: prefs.watchlist,
      isWatched: (symbol: string) => prefs.watchlist.includes(symbol.toUpperCase()),
      toggleWatch,
      visibleHomeSections: prefs.visibleHomeSections,
      isHomeSectionVisible: (key: string) => prefs.visibleHomeSections[key] ?? true,
      toggleHomeSection,
      portfolioBaseCurrency: prefs.portfolioBaseCurrency,
      setPortfolioBaseCurrency,
    }),
    [prefs, toggleWatch, toggleHomeSection, setPortfolioBaseCurrency],
  );

  return (
    <PreferencesContext.Provider value={value}>{children}</PreferencesContext.Provider>
  );
}

export function usePreferences(): PreferencesValue {
  const ctx = useContext(PreferencesContext);
  if (!ctx) {
    throw new Error("usePreferences must be used within PreferencesProvider");
  }
  return ctx;
}
