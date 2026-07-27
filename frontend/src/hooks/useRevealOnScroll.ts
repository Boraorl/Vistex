"use client";

import { useEffect, useRef, useState } from "react";

type Options = {
  /** Fraction of the element that must be visible before it reveals. */
  threshold?: number;
  /** Shifts the root bounding box, e.g. to reveal slightly before entering view. */
  rootMargin?: string;
};

/**
 * Toggles visibility from scroll position: elements fade/slide in when they enter
 * the viewport and fade back out when they leave — so scrolling up "un-builds"
 * sections the same way scrolling down reveals them.
 *
 * Respects prefers-reduced-motion by keeping `visible: true` always.
 */
export function useRevealOnScroll<T extends HTMLElement>(
  options: Options = {},
): { ref: React.RefObject<T | null>; visible: boolean } {
  const { threshold = 0.12, rootMargin = "0px 0px -40px 0px" } = options;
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
          setVisible(entry.isIntersecting);
        }
      },
      { threshold, rootMargin },
    );

    observer.observe(node);
    return () => observer.disconnect();
  }, [threshold, rootMargin]);

  return { ref, visible };
}
