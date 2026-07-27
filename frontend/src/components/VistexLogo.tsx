type Props = {
  /** Height of the mark in px — wordmark scales with it via font-size. */
  size?: number;
  /** Hide the "Vistex" wordmark and render just the mark (e.g. favicon-style use). */
  markOnly?: boolean;
  className?: string;
};

/**
 * Vistex brand mark: a rising market line that breaks into a corner arrow
 * (trending-up glyph). Uses `currentColor` so it inherits `--brand` across
 * dark / light themes.
 */
export function VistexLogo({ size = 28, markOnly = false, className }: Props) {
  return (
    <span className={["vistex-logo", className].filter(Boolean).join(" ")}>
      <svg
        width={size}
        height={size}
        viewBox="0 0 32 32"
        fill="none"
        role="img"
        aria-label="Vistex"
        className="vistex-logo__mark"
      >
        <path
          d="M7 23L15 15L21 9"
          stroke="currentColor"
          strokeWidth="2.6"
          strokeLinecap="round"
          strokeLinejoin="round"
        />
        <path
          d="M16 9H24V17"
          stroke="currentColor"
          strokeWidth="2.6"
          strokeLinecap="round"
          strokeLinejoin="round"
        />
        <circle cx="7" cy="23" r="1.5" fill="currentColor" opacity="0.55" />
        <circle cx="15" cy="15" r="1.4" fill="currentColor" opacity="0.7" />
        <circle cx="24" cy="9" r="2.1" fill="currentColor" />
      </svg>
      {markOnly ? null : <span className="vistex-logo__word">Vistex</span>}
    </span>
  );
}
