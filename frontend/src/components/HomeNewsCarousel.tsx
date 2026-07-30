"use client";

import Link from "next/link";
import { useCallback, useEffect, useState } from "react";
import { fetchNewsHeadlines } from "@/lib/api";
import { acquireMarketHub, onHubEvent, releaseMarketHub } from "@/lib/marketHub";
import { formatRelativeTime } from "@/lib/format";
import { resolveNewsImageUrl } from "@/lib/newsImages";
import { prefetchNewsDetail } from "@/lib/newsDetailCache";
import type { NewsArticle } from "@/lib/types";

const ROTATE_MS = 5_500;
const POLL_MS = 30_000;

export function HomeNewsCarousel() {
  const [headlines, setHeadlines] = useState<NewsArticle[]>([]);
  const [index, setIndex] = useState(0);

  const load = useCallback(async (signal?: AbortSignal) => {
    try {
      const data = await fetchNewsHeadlines(5, { signal });
      if (signal?.aborted) {
        return;
      }
      setHeadlines(data);
      setIndex((i) => (data.length === 0 ? 0 : Math.min(i, data.length - 1)));
    } catch {
      // Keep last good set.
    }
  }, []);

  useEffect(() => {
    const controller = new AbortController();
    void load(controller.signal);

    let unsubscribe: (() => void) | undefined;
    let cancelled = false;

    void (async () => {
      const hub = await acquireMarketHub();
      if (cancelled || !hub) {
        return;
      }
      unsubscribe = onHubEvent(hub, "newsUpdated", () => {
        void load();
      });
    })();

    const poll = window.setInterval(() => {
      void load();
    }, POLL_MS);

    return () => {
      cancelled = true;
      controller.abort();
      window.clearInterval(poll);
      unsubscribe?.();
      releaseMarketHub();
    };
  }, [load]);

  useEffect(() => {
    if (headlines.length === 0) {
      return;
    }
    const id = window.setInterval(() => {
      setIndex((i) => (i + 1) % headlines.length);
    }, ROTATE_MS);
    return () => window.clearInterval(id);
  }, [headlines.length]);

  if (headlines.length === 0) {
    return null;
  }

  return (
    <section className="headline-carousel" aria-roledescription="carousel" aria-label="Top stories">
      <div className="headline-carousel__viewport">
        <div
          className="headline-carousel__track"
          style={{ transform: `translateX(-${index * 100}%)` }}
        >
          {headlines.map((article) => {
            const imageUrl = resolveNewsImageUrl(article.imageUrl);
            return (
            <article key={article.id} className="headline-slide">
              <Link
                href={`/news/${article.id}`}
                className="headline-slide__link"
                onPointerEnter={() => prefetchNewsDetail(article.id)}
                onFocus={() => prefetchNewsDetail(article.id)}
              >
                <div
                  className={
                    imageUrl
                      ? "headline-slide__media"
                      : "headline-slide__media headline-slide__media--fallback"
                  }
                  style={
                    imageUrl
                      ? { backgroundImage: `url(${imageUrl})` }
                      : undefined
                  }
                >
                  <div className="headline-slide__veil" />
                  <div className="headline-slide__content">
                    <p className="headline-slide__kicker">Top story</p>
                    <h2 className="headline-slide__title">{article.title}</h2>
                    {article.summary ? (
                      <p className="headline-slide__summary">{article.summary}</p>
                    ) : null}
                    <p className="headline-slide__meta">
                      <span>{article.source}</span>
                      <span className="headline-slide__dot">·</span>
                      <span>{formatRelativeTime(article.publishedAt)}</span>
                      {(article.sourceCount ?? 1) > 1 ? (
                        <>
                          <span className="headline-slide__dot">·</span>
                          <span>{article.sourceCount} sources</span>
                        </>
                      ) : null}
                      {article.category ? (
                        <>
                          <span className="headline-slide__dot">·</span>
                          <span>{article.category}</span>
                        </>
                      ) : null}
                    </p>
                  </div>
                </div>
              </Link>
            </article>
            );
          })}
        </div>
      </div>

      <div className="headline-carousel__dots" role="tablist" aria-label="Headlines">
        {headlines.map((article, i) => (
          <button
            key={article.id}
            type="button"
            role="tab"
            className={
              i === index
                ? "headline-carousel__dot headline-carousel__dot--active"
                : "headline-carousel__dot"
            }
            aria-label={`Show story ${i + 1}`}
            aria-selected={i === index}
            onClick={() => setIndex(i)}
          />
        ))}
      </div>
    </section>
  );
}
