import { Suspense } from "react";
import NewsPageClient from "./NewsPageClient";

export default function NewsPage() {
  return (
    <Suspense fallback={<p className="empty">Loading…</p>}>
      <NewsPageClient />
    </Suspense>
  );
}
