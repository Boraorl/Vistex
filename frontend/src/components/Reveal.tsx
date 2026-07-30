"use client";

import type { ElementType, ReactNode } from "react";
import { useRevealOnScroll } from "@/hooks/useRevealOnScroll";

type Props = {
  children: ReactNode;
  /** Rendered element/tag, defaults to `div`. */
  as?: ElementType;
  className?: string;
  /** Stagger index — multiplied by a small delay so grouped items cascade in. */
  index?: number;
  /** Per-step delay in ms used with `index`. Capped internally to avoid long tails. */
  step?: number;
  style?: React.CSSProperties;
  /** Passthrough for simple data-/aria- attributes (e.g. `data-tone`). */
  [dataOrAria: `data-${string}`]: unknown;
};

const MAX_STAGGER_ITEMS = 10;

/** Fade-up-on-scroll wrapper (one-shot — stays visible after first reveal). */
export function Reveal({
  children,
  as: Tag = "div",
  className,
  index = 0,
  step = 60,
  style,
  ...rest
}: Props) {
  const { ref, visible } = useRevealOnScroll<HTMLElement>();
  const delay = Math.min(index, MAX_STAGGER_ITEMS) * Math.min(step, 40);

  const classes = ["reveal", visible ? "reveal--visible" : "", className]
    .filter(Boolean)
    .join(" ");

  return (
    <Tag
      ref={ref as never}
      className={classes}
      style={visible && delay > 0 ? { ...style, transitionDelay: `${delay}ms` } : style}
      {...rest}
    >
      {children}
    </Tag>
  );
}
