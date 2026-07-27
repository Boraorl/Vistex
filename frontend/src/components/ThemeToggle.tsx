"use client";

import { THEMES } from "@/lib/theme";
import { useTheme } from "@/components/ThemeProvider";

const LABELS: Record<string, string> = {
  dark: "Dark",
  light: "Light",
};

export function ThemeToggle() {
  const { theme, setTheme } = useTheme();

  return (
    <div className="theme-toggle" role="radiogroup" aria-label="Theme">
      {THEMES.map((option) => (
        <button
          key={option}
          type="button"
          role="radio"
          aria-checked={theme === option}
          className={
            theme === option ? "theme-toggle__opt theme-toggle__opt--active" : "theme-toggle__opt"
          }
          onClick={() => setTheme(option)}
          title={`${LABELS[option]} theme`}
        >
          {LABELS[option]}
        </button>
      ))}
    </div>
  );
}
