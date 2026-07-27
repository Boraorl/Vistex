import type { Metadata } from "next";
import { JetBrains_Mono, Outfit, Source_Sans_3 } from "next/font/google";
import { AppProviders } from "@/components/AppProviders";
import { THEME_NO_FLASH_SCRIPT } from "@/lib/theme";
import "./globals.css";

const display = Outfit({
  variable: "--font-display",
  subsets: ["latin"],
  weight: ["500", "600", "700"],
});

const body = Source_Sans_3({
  variable: "--font-body",
  subsets: ["latin"],
  weight: ["400", "500", "600", "700"],
});

const mono = JetBrains_Mono({
  variable: "--font-mono",
  subsets: ["latin"],
  weight: ["400", "500"],
});

export const metadata: Metadata = {
  title: "Vistex",
  description: "Live markets, news, and personal portfolio tracking",
  icons: {
    icon: "/icon.svg",
  },
};

export default function RootLayout({
  children,
}: Readonly<{
  children: React.ReactNode;
}>) {
  return (
    // Default data-theme must match SSR + DEFAULT_THEME. The head script may
    // overwrite it from localStorage before paint; suppressHydrationWarning is
    // required so React does not treat that intentional attribute difference
    // as a hydration error (same pattern as next-themes).
    <html lang="en" data-theme="dark" suppressHydrationWarning>
      <head>
        <script
          dangerouslySetInnerHTML={{ __html: THEME_NO_FLASH_SCRIPT }}
        />
      </head>
      <body
        className={`${display.variable} ${body.variable} ${mono.variable}`}
        suppressHydrationWarning
      >
        <div className="shell">
          <AppProviders>{children}</AppProviders>
        </div>
      </body>
    </html>
  );
}
