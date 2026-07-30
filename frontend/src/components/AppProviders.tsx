"use client";

import { ConnectionStatusBar } from "@/components/ConnectionStatusBar";
import { GlobalSearchProvider } from "@/components/GlobalSearchProvider";
import { MarketLiveProvider } from "@/components/MarketLiveProvider";
import { PreferencesProvider } from "@/components/PreferencesProvider";
import { SiteFooter } from "@/components/SiteFooter";
import { SiteHeader } from "@/components/SiteHeader";
import { ThemeProvider } from "@/components/ThemeProvider";

export function AppProviders({ children }: { children: React.ReactNode }) {
  return (
    <ThemeProvider>
      <PreferencesProvider>
        <MarketLiveProvider>
          <GlobalSearchProvider>
            <SiteHeader />
            <ConnectionStatusBar />
            {children}
            <SiteFooter />
          </GlobalSearchProvider>
        </MarketLiveProvider>
      </PreferencesProvider>
    </ThemeProvider>
  );
}
