import { fetchNewsById } from "@/lib/api";
import type { NewsArticleDetail } from "@/lib/types";

const inflight = new Map<string, Promise<NewsArticleDetail>>();
const resolved = new Map<string, NewsArticleDetail>();

/** Warm the detail cache on hover so the click often hits an in-flight or finished fetch. */
export function prefetchNewsDetail(id: string): void {
  if (!id || resolved.has(id) || inflight.has(id)) {
    return;
  }

  const request = fetchNewsById(id)
    .then((data) => {
      resolved.set(id, data);
      inflight.delete(id);
      return data;
    })
    .catch((err) => {
      inflight.delete(id);
      throw err;
    });

  inflight.set(id, request);
}

export async function getNewsDetail(
  id: string,
  init?: RequestInit,
): Promise<NewsArticleDetail> {
  const cached = resolved.get(id);
  if (cached) {
    return cached;
  }

  const pending = inflight.get(id);
  if (pending) {
    return pending;
  }

  const request = fetchNewsById(id, init)
    .then((data) => {
      resolved.set(id, data);
      inflight.delete(id);
      return data;
    })
    .catch((err) => {
      inflight.delete(id);
      throw err;
    });

  inflight.set(id, request);
  return request;
}
