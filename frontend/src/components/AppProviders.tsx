"use client";

import { GlobalSearchProvider } from "@/components/GlobalSearchProvider";
import { MarketLiveProvider } from "@/components/MarketLiveProvider";
import { PreferencesProvider } from "@/components/PreferencesProvider";
import { SiteHeader } from "@/components/SiteHeader";
import { ThemeProvider } from "@/components/ThemeProvider";

export function AppProviders({ children }: { children: React.ReactNode }) {
  return (
    <ThemeProvider>
      <PreferencesProvider>
        <MarketLiveProvider>
          <GlobalSearchProvider>
            <SiteHeader />
            {children}
          </GlobalSearchProvider>
        </MarketLiveProvider>
      </PreferencesProvider>
    </ThemeProvider>
  );
}
