"use client";

import Link from "next/link";
import { useState } from "react";
import { formatRelativeTime } from "@/lib/format";
import { prefetchNewsDetail } from "@/lib/newsDetailCache";
import type { NewsArticle } from "@/lib/types";

type Props = {
  articles: NewsArticle[];
  loading?: boolean;
};

function NewsThumb({ src }: { src: string }) {
  const [failed, setFailed] = useState(false);
  if (failed || !isUsableNewsImage(src)) {
    return null;
  }

  return (
    <span className="news-item__media" aria-hidden>
      {/* eslint-disable-next-line @next/next/no-img-element */}
      <img
        src={src}
        alt=""
        className="news-item__thumb"
        width={108}
        height={78}
        loading="lazy"
        decoding="async"
        onError={() => setFailed(true)}
      />
    </span>
  );
}

function isUsableNewsImage(url: string): boolean {
  const value = url.toLowerCase();
  return !(
    value.includes("world_news") ||
    value.includes("no_image") ||
    value.includes("placeholder") ||
    value.includes("default-news") ||
    value.includes("_108x81") ||
    value.includes("_100x75") ||
    value.includes("_80x60")
  );
}

/** Feed: Importance only — Coverage / Conf / Reliability live on the detail page. */
function TaxonomyBadges({ article }: { article: NewsArticle }) {
  if (!article.importance) {
    return null;
  }

  return (
    <span className="news-item__badges">
      <span
        className={`news-badge news-badge--importance news-badge--${article.importance.toLowerCase()}`}
      >
        {article.importance}
      </span>
    </span>
  );
}

export function NewsList({ articles, loading }: Props) {
  if (articles.length === 0) {
    if (loading) {
      return null;
    }
    return <p className="empty">No news yet.</p>;
  }

  return (
    <ul className="news-list">
      {articles.map((article) => (
        <li key={article.id} className="news-item">
          <Link
            href={`/news/${article.id}`}
            className="news-item__link"
            onPointerEnter={() => prefetchNewsDetail(article.id)}
            onFocus={() => prefetchNewsDetail(article.id)}
          >
            {article.imageUrl ? <NewsThumb src={article.imageUrl} /> : null}
            <span className="news-item__body">
              <TaxonomyBadges article={article} />
              <span className="news-item__title">{article.title}</span>
              {article.summary ? (
                <span className="news-item__summary">{article.summary}</span>
              ) : null}
              <span className="news-item__meta">
                <span className="news-item__source">{article.source}</span>
                <span className="news-item__dot">•</span>
                <span className="news-item__time">
                  {formatRelativeTime(article.publishedAt)}
                </span>
              </span>
            </span>
          </Link>
        </li>
      ))}
    </ul>
  );
}
