"use client";

import Link from "next/link";
import { useEffect, useRef, useState } from "react";
import { SymbolChips } from "@/components/SymbolChips";
import { formatRelativeTime } from "@/lib/format";
import { resolveNewsImageUrl } from "@/lib/newsImages";
import { prefetchNewsDetail } from "@/lib/newsDetailCache";
import type { NewsArticle } from "@/lib/types";

type Props = {
  articles: NewsArticle[];
  loading?: boolean;
};

function NewsThumb({ src }: { src: string }) {
  const [failed, setFailed] = useState(false);
  const [loaded, setLoaded] = useState(false);
  const imgRef = useRef<HTMLImageElement | null>(null);
  const resolved = resolveNewsImageUrl(src);

  useEffect(() => {
    const img = imgRef.current;
    if (img?.complete && img.naturalWidth > 0) {
      setLoaded(true);
    }
  }, [resolved]);

  if (failed || !resolved) {
    return null;
  }

  return (
    <span className="news-item__media" aria-hidden>
      {/* eslint-disable-next-line @next/next/no-img-element */}
      <img
        ref={imgRef}
        src={resolved}
        alt=""
        className={`news-item__thumb${loaded ? " news-item__thumb--loaded" : ""}`}
        width={108}
        height={78}
        loading="lazy"
        decoding="async"
        referrerPolicy="no-referrer"
        onLoad={() => setLoaded(true)}
        onError={() => setFailed(true)}
      />
    </span>
  );
}

/** Importance chip on the feed list. */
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

export function NewsList({ articles }: Props) {
  if (articles.length === 0) {
    return null;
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
          {article.symbols && article.symbols.length > 0 ? (
            <SymbolChips symbols={article.symbols} limit={4} className="news-item__symbols" />
          ) : null}
        </li>
      ))}
    </ul>
  );
}
