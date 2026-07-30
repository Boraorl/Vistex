"use client";

import { useEffect, useMemo, useState } from "react";
import Link from "next/link";
import { PageShell } from "@/components/PageShell";
import { SymbolChips } from "@/components/SymbolChips";
import { useLiveNews } from "@/hooks/useLiveQuotes";
import { getNewsDetail } from "@/lib/newsDetailCache";
import { formatRelativeTime } from "@/lib/format";
import { reliabilityBand } from "@/lib/freshness";
import { resolveNewsImageUrl } from "@/lib/newsImages";
import type { NewsArticleDetail } from "@/lib/types";

type Props = {
  id: string;
};

export function NewsDetailClient({ id }: Props) {
  const { articles } = useLiveNews();
  const seed = useMemo(
    () => articles.find((a) => a.id === id) ?? null,
    [articles, id],
  );

  const [article, setArticle] = useState<NewsArticleDetail | null>(() =>
    seed
      ? {
          ...seed,
          contentHtml: null,
        }
      : null,
  );
  const [error, setError] = useState<string | null>(null);
  const [loading, setLoading] = useState(() => seed === null);
  const [bodySettled, setBodySettled] = useState(false);

  useEffect(() => {
    if (!seed || article) {
      return;
    }
    setArticle({ ...seed, contentHtml: null });
    setLoading(false);
  }, [seed, article]);

  useEffect(() => {
    const controller = new AbortController();
    setBodySettled(false);
    void (async () => {
      try {
        const data = await getNewsDetail(id, { signal: controller.signal });
        if (!controller.signal.aborted) {
          setArticle(data);
          setError(null);
          setLoading(false);
          setBodySettled(true);
        }
      } catch (err) {
        if (!controller.signal.aborted) {
          // Keep the seeded title/summary visible if we already have it.
          if (!seed && !article) {
            setError(err instanceof Error ? err.message : "Failed to load article");
          }
          setLoading(false);
          setBodySettled(true);
        }
      }
    })();

    return () => controller.abort();
    // eslint-disable-next-line react-hooks/exhaustive-deps -- only refetch when the route id changes
  }, [id]);

  const fetchingBody = !!article && article.contentHtml == null && !error && !bodySettled;
  const heroUrl = resolveNewsImageUrl(article?.imageUrl);

  return (
    <PageShell title={article?.title ?? seed?.title ?? "Article"} reveal={false}>
      <p className="news-detail__back">
        <Link href="/news">← Back to News</Link>
      </p>

      {error && !article ? <p className="error-banner">{error}</p> : null}
      {loading && !article ? <p className="empty">Loading…</p> : null}

      {article ? (
        <article className="news-detail">
          <div className="news-detail__meta">
            <span className="news-item__source">{article.source}</span>
            <span className="news-item__dot">•</span>
            <span>{formatRelativeTime(article.publishedAt)}</span>
          </div>

          <div className="news-item__badges" style={{ marginBottom: "0.85rem" }}>
            {article.importance ? (
              <span
                className={`news-badge news-badge--importance news-badge--${article.importance.toLowerCase()}`}
              >
                {article.importance}
              </span>
            ) : null}
            <span className="news-badge news-badge--coverage">
              Coverage {(article.sourceCount ?? 1)} source
              {(article.sourceCount ?? 1) === 1 ? "" : "s"}
            </span>
            {typeof article.importanceConfidence === "number" ? (
              <span className="news-badge news-badge--confidence" title="Importance confidence">
                Confidence {Math.round(article.importanceConfidence * 100)}
              </span>
            ) : null}
            {reliabilityBand(article.sourceReliability) ? (
              <span
                className={`news-badge news-badge--reliability news-badge--${reliabilityBand(article.sourceReliability)!.toLowerCase()}`}
                title="Source reliability"
              >
                Reliability {reliabilityBand(article.sourceReliability)}
              </span>
            ) : null}
          </div>

          {article.symbols && article.symbols.length > 0 ? (
            <div className="news-detail__symbols">
              <p className="news-detail__symbols-label">Related assets</p>
              <SymbolChips symbols={article.symbols} limit={10} />
              {article.symbols[0] ? (
                <Link
                  href={`/news?symbol=${encodeURIComponent(article.symbols[0])}`}
                  className="news-detail__symbols-more"
                >
                  More on {article.symbols[0]}
                </Link>
              ) : null}
            </div>
          ) : null}

          {article.alsoReportedBy && article.alsoReportedBy.length > 0 ? (
            <div className="news-detail__also">
              <p className="news-detail__also-label">Also reported by</p>
              <ul className="news-detail__also-list">
                {article.alsoReportedBy.map((src) => (
                  <li key={`${src.source}-${src.url}`}>
                    <a href={src.url} target="_blank" rel="noopener noreferrer">
                      {src.source}
                    </a>
                  </li>
                ))}
              </ul>
            </div>
          ) : null}

          {heroUrl ? (
            // eslint-disable-next-line @next/next/no-img-element
            <img src={heroUrl} alt="" className="news-detail__hero" referrerPolicy="no-referrer" />
          ) : null}

          {article.contentHtml ? (
            <div
              className="news-detail__content"
              dangerouslySetInnerHTML={{ __html: article.contentHtml }}
            />
          ) : article.summary ? (
            <>
              <p className="news-detail__summary">{article.summary}</p>
              {fetchingBody ? (
                <p className="news-detail__loading">Loading full article…</p>
              ) : (
                <p className="news-detail__loading">
                  Full text isn’t available from this publisher. Use the original
                  article link below.
                </p>
              )}
            </>
          ) : fetchingBody ? (
            <p className="empty">Loading full article…</p>
          ) : (
            <p className="empty">
              Full text isn’t available from this publisher yet. Open the original
              article below.
            </p>
          )}

          <p className="news-detail__original">
            <a href={article.url} target="_blank" rel="noopener noreferrer">
              Open original article
            </a>
          </p>
        </article>
      ) : null}
    </PageShell>
  );
}
