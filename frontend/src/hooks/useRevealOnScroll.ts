"use client";

import { useEffect, useRef, useState } from "react";

type Options = {
  /** Fraction of the element that must be visible before it reveals. */
  threshold?: number;
  /** Shifts the root bounding box, e.g. to reveal slightly before entering view. */
  rootMargin?: string;
};

/**
 * One-shot scroll reveal: fades/slides in when the element enters the viewport,
 * then stays visible. Re-hiding on leave caused white flashes during fast scroll
 * (especially on light theme where the page background shows through).
 *
 * Respects prefers-reduced-motion by keeping `visible: true` always.
 */
export function useRevealOnScroll<T extends HTMLElement>(
  options: Options = {},
): { ref: React.RefObject<T | null>; visible: boolean } {
  const { threshold = 0.08, rootMargin = "0px 0px -24px 0px" } = options;
  const ref = useRef<T | null>(null);
  const [visible, setVisible] = useState(false);

  useEffect(() => {
    const node = ref.current;
    if (!node) {
      return;
    }

    const reduceMotion =
      typeof window !== "undefined" &&
      window.matchMedia?.("(prefers-reduced-motion: reduce)").matches;

    if (reduceMotion || typeof IntersectionObserver === "undefined") {
      setVisible(true);
      return;
    }

    const observer = new IntersectionObserver(
      (entries) => {
        for (const entry of entries) {
          if (!entry.isIntersecting) {
            continue;
          }
          setVisible(true);
          observer.unobserve(entry.target);
        }
      },
      { threshold, rootMargin },
    );

    observer.observe(node);
    return () => observer.disconnect();
  }, [threshold, rootMargin]);

  return { ref, visible };
}
