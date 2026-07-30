"use client";

import Link from "next/link";

type Props = {
  symbols?: string[] | null;
  /** Max chips to show before "+N". */
  limit?: number;
  className?: string;
};

/** Links enriched news symbols (or calendar affectedSymbols) into the asset graph. */
export function SymbolChips({ symbols, limit = 6, className }: Props) {
  const list = (symbols ?? [])
    .map((s) => s.trim().toUpperCase())
    .filter(Boolean)
    .filter((s, i, arr) => arr.indexOf(s) === i);

  if (list.length === 0) return null;

  const shown = list.slice(0, limit);
  const rest = list.length - shown.length;

  return (
    <span className={["symbol-chips", className].filter(Boolean).join(" ")}>
      {shown.map((symbol) => (
        <Link
          key={symbol}
          href={`/asset/${encodeURIComponent(symbol)}`}
          className="symbol-chip"
          onClick={(e) => e.stopPropagation()}
        >
          {symbol}
        </Link>
      ))}
      {rest > 0 ? <span className="symbol-chip symbol-chip--more">+{rest}</span> : null}
    </span>
  );
}
