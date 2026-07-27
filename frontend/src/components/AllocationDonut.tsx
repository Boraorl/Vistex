"use client";

import { useMemo } from "react";
import type { PortfolioAllocationSlice } from "@/lib/types";

type Props = {
  title: string;
  slices: PortfolioAllocationSlice[];
  baseCurrency: string;
  formatValue: (value: number, currency: string) => string;
  colorFor: (key: string) => string;
};

const SIZE = 160;
const STROKE = 22;
const RADIUS = (SIZE - STROKE) / 2;
const CIRCUMFERENCE = 2 * Math.PI * RADIUS;

/**
 * Dependency-free SVG donut — one stroked circle per slice, offset by cumulative
 * percentage so far. Same "no charting library" philosophy as PriceChart: keeps
 * the bundle light and lets each ring inherit the site's own palette/theme.
 */
export function AllocationDonut({ title, slices, baseCurrency, formatValue, colorFor }: Props) {
  const segments = useMemo(() => {
    let cumulativePercent = 0;
    return slices.map((slice) => {
      const length = (slice.percent / 100) * CIRCUMFERENCE;
      const segment = {
        slice,
        dasharray: `${length.toFixed(2)} ${(CIRCUMFERENCE - length).toFixed(2)}`,
        dashoffset: -((cumulativePercent / 100) * CIRCUMFERENCE).toFixed(2),
        color: colorFor(slice.key),
      };
      cumulativePercent += slice.percent;
      return segment;
    });
  }, [slices, colorFor]);

  return (
    <div className="donut-card">
      <h3 className="donut-card__title">{title}</h3>

      {slices.length === 0 ? (
        <p className="empty empty--inset">No holdings yet.</p>
      ) : (
        <div className="donut-card__body">
          <svg viewBox={`0 0 ${SIZE} ${SIZE}`} className="donut-card__svg" role="img" aria-label={title}>
            <circle
              cx={SIZE / 2}
              cy={SIZE / 2}
              r={RADIUS}
              fill="none"
              stroke="var(--line)"
              strokeWidth={STROKE}
            />
            <g transform={`rotate(-90 ${SIZE / 2} ${SIZE / 2})`}>
              {segments.map(({ slice, dasharray, dashoffset, color }) => (
                <circle
                  key={slice.key}
                  cx={SIZE / 2}
                  cy={SIZE / 2}
                  r={RADIUS}
                  fill="none"
                  stroke={color}
                  strokeWidth={STROKE}
                  strokeDasharray={dasharray}
                  strokeDashoffset={dashoffset}
                />
              ))}
            </g>
          </svg>

          <ul className="donut-card__legend">
            {slices.map((slice) => (
              <li key={slice.key} className="donut-card__legend-row">
                <span
                  className="donut-card__dot"
                  style={{ background: colorFor(slice.key) }}
                  aria-hidden
                />
                <span className="donut-card__legend-key">{slice.key}</span>
                <span className="donut-card__legend-value">
                  {formatValue(slice.marketValueBase, baseCurrency)} · {slice.percent.toFixed(1)}%
                </span>
              </li>
            ))}
          </ul>
        </div>
      )}
    </div>
  );
}
