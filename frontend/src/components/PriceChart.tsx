"use client";

import { useMemo, useRef, useState } from "react";
import type { ChartPoint } from "@/lib/types";

type Props = {
  points: ChartPoint[];
  formatPrice: (price: number) => string;
  formatTime: (timestampMs: number) => string;
};

const VIEW_W = 640;
const VIEW_H = 220;
const PAD_Y = 12;

type PlottedPoint = { x: number; y: number; point: ChartPoint };

/**
 * Minimal dependency-free SVG line/area chart. Built in-house (rather than
 * pulling in a charting library) so it can inherit the site's theme colors
 * and stay light on a page that already renders a lot of live-updating rows.
 */
export function PriceChart({ points, formatPrice, formatTime }: Props) {
  const containerRef = useRef<HTMLDivElement>(null);
  const [hoverIndex, setHoverIndex] = useState<number | null>(null);

  const { coords, linePath, areaPath, min, max, tone } = useMemo(() => {
    if (points.length === 0) {
      return {
        coords: [] as PlottedPoint[],
        linePath: "",
        areaPath: "",
        min: 0,
        max: 0,
        tone: "flat" as const,
      };
    }

    const prices = points.map((p) => p.price);
    let lo = Math.min(...prices);
    let hi = Math.max(...prices);
    if (lo === hi) {
      lo -= lo * 0.005 || 1;
      hi += hi * 0.005 || 1;
    }

    const usableH = VIEW_H - PAD_Y * 2;
    const plotted: PlottedPoint[] = points.map((point, i) => {
      const x = points.length > 1 ? (i / (points.length - 1)) * VIEW_W : 0;
      const y = PAD_Y + usableH - ((point.price - lo) / (hi - lo)) * usableH;
      return { x, y, point };
    });

    const line = plotted
      .map(({ x, y }, i) => `${i === 0 ? "M" : "L"}${x.toFixed(2)},${y.toFixed(2)}`)
      .join(" ");
    const area = `${line} L${VIEW_W},${VIEW_H} L0,${VIEW_H} Z`;

    const trendTone = prices[prices.length - 1]! >= prices[0]! ? ("up" as const) : ("down" as const);

    return { coords: plotted, linePath: line, areaPath: area, min: lo, max: hi, tone: trendTone };
  }, [points]);

  if (points.length === 0) {
    return <div className="price-chart price-chart--empty">No chart data yet.</div>;
  }

  const colorVar = tone === "up" ? "var(--up)" : "var(--down)";
  const gradientId = `price-chart-fill-${tone}`;
  const hovered = hoverIndex !== null ? coords[hoverIndex] : null;

  const handleMove = (event: React.MouseEvent<HTMLDivElement>) => {
    const rect = containerRef.current?.getBoundingClientRect();
    if (!rect || rect.width === 0) {
      return;
    }
    const fraction = Math.min(1, Math.max(0, (event.clientX - rect.left) / rect.width));
    const index = Math.round(fraction * (points.length - 1));
    setHoverIndex(index);
  };

  return (
    <div
      ref={containerRef}
      className="price-chart"
      onMouseMove={handleMove}
      onMouseLeave={() => setHoverIndex(null)}
    >
      <svg className="price-chart__svg" viewBox={`0 0 ${VIEW_W} ${VIEW_H}`} preserveAspectRatio="none">
        <defs>
          <linearGradient id={gradientId} x1="0" y1="0" x2="0" y2="1">
            <stop offset="0%" stopColor={colorVar} stopOpacity={0.28} />
            <stop offset="100%" stopColor={colorVar} stopOpacity={0} />
          </linearGradient>
        </defs>

        <path d={areaPath} fill={`url(#${gradientId})`} stroke="none" />
        <path
          d={linePath}
          fill="none"
          stroke={colorVar}
          strokeWidth={2}
          strokeLinejoin="round"
          strokeLinecap="round"
        />

        {hovered ? (
          <>
            <line
              x1={hovered.x}
              x2={hovered.x}
              y1={PAD_Y}
              y2={VIEW_H - PAD_Y}
              stroke={colorVar}
              strokeOpacity={0.35}
              strokeWidth={1}
            />
            <circle cx={hovered.x} cy={hovered.y} r={4} fill={colorVar} />
          </>
        ) : null}
      </svg>

      <div className="price-chart__axis">
        <span>{formatPrice(max)}</span>
        <span>{formatPrice(min)}</span>
      </div>

      {hovered ? (
        <div className="price-chart__tooltip" style={{ left: `${(hovered.x / VIEW_W) * 100}%` }}>
          <strong>{formatPrice(hovered.point.price)}</strong>
          <span>{formatTime(hovered.point.timestampMs)}</span>
        </div>
      ) : null}
    </div>
  );
}
