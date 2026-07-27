# Vistex roadmap

This document separates **what ships as v1.0** from **v1.1 Financial News Intelligence**. v1.0 feature development is frozen; **v1.1 sprints 1–4 are implemented** — see [docs/V1.1_SPRINTS.md](docs/V1.1_SPRINTS.md) for the detailed changelog.

---

## Vistex v1.0 — Market Intelligence Platform (current)

**Theme:** Ingest live and historical market data, cache intelligently, and present a cohesive panel — portfolio, heatmap, assets, and **RSS news aggregation** (headlines + detail where publishers allow).

### Shipped capabilities

| Area | What it does |
|------|----------------|
| Live market data | Multi-provider quotes, SignalR + REST fallback |
| Portfolio | Ledger, summary, performance chart, allocation donuts, FX bases |
| Heatmap | Live tiles, movers, asset navigation |
| Asset pages | Charts (local-first), profile lite, client-side related news matching |
| Global search | Quotes + headlines (client-side) |
| News pipeline | RSS ingest, URL dedupe, title-based duplicate linking, Postgres storage, optional scrape |
| Cache architecture | Redis cache-aside, historical price store, retention worker |
| Ops | Docker Compose, GitHub Actions CI, health checks |

### v1.0 news scope (explicitly *not* intelligence)

- Aggregate headlines from configured RSS feeds  
- Store articles; link duplicates in the database (`DuplicateOfId`)  
- List/detail UI; publisher policy for blocked scrapers (e.g. Investing.com excluded from in-app reader)  
- Duplicate links exist in DB (`DuplicateOfId`) — **coverage UX shipped in v1.1 Sprint 1**  
- **Not in v1.0:** symbol index, category/importance/sentiment, provider health dashboard  

**v1.0 close-out:** demo script, architecture diagrams, screenshots — see [docs/DEMO.md](docs/DEMO.md).

---

## Vistex v1.1 — Financial News Intelligence

**Theme:** Differentiation moves from *fetching* news to *processing* it — canonical events, symbol graph, enrichment, and observability. **No LLM requirement** for v1.1; rule-based enrichment and data engineering first.

**Status:** ✅ Sprints 1–4 done (see [docs/V1.1_SPRINTS.md](docs/V1.1_SPRINTS.md)).

```mermaid
flowchart LR
  RSS[RSS ingest] --> Norm[Normalize]
  Norm --> Dedupe[Duplicate detection]
  Dedupe --> Enrich[Enrichment worker]
  Enrich --> DB[(Postgres)]
  DB --> API[REST + SignalR]
  API --> UI[Panel]
```

Enrichment runs **after** ingest (async), on **canonical** rows only.

---

### Sprint 1 — Canonical feed (product face of existing dedupe)

**Goal:** User sees one story per event, with coverage transparency (Bloomberg-style).

| Item | Description |
|------|-------------|
| Canonical-only list API | Default `GET /news` returns `DuplicateOfId == null` only |
| Also reported by | DTO: primary source + `alsoReportedBy[]` (names + optional URLs) |
| Coverage count | `coverageCount` = 1 + linked duplicates |
| Detail UX | Event detail lists all source links under one headline |
| Headlines carousel | Align DTO with same canonical + coverage model |

**Acceptance:** “Fed raises rates” appears once with “Also reported by: CNBC, Yahoo, BBC” and “4 sources”.

**Status:** ✅ Done (uses existing `DuplicateOfId`; no `NewsEvent` table)

---

### Sprint 2 — Symbol extraction & impact

**Goal:** Related news, portfolio news, and heatmap → news are **backend-driven**, not title search on the client.

| Item | Description |
|------|-------------|
| `NewsArticleSymbol` | `NewsId`, `Symbol`, `Confidence`, `MatchType` (ticker / alias / keyword) |
| Enrichment worker | Match against tradable universe + alias dictionary (from market catalog) |
| APIs | `GET /news?symbol=`, asset-scoped news endpoint |
| Portfolio news | Headlines touching any held symbol |
| Heatmap news | Click tile → filtered news |
| News impact (optional in sprint) | 24h counts per symbol; badge on asset page; “Top news impact” widget |

**Acceptance:** NVDA asset page shows related stories from DB join; `relatedNews.ts` removed or fallback-only.

**Status:** ✅ Done

---

### Sprint 3 — Category & importance (event-level)

**Goal:** Filterable news and smarter home/hero selection.

| Item | Description |
|------|-------------|
| Category | Macro, Equity, Crypto, FX, Commodity (rule-based: feed hint + keywords + symbol asset class) |
| Importance | High / Medium / Low on **canonical event**, not each RSS row |
| Signals | Macro keywords, `coverageCount`, earnings vs fluff heuristics |
| UI | News page filters; optional home preset (e.g. Macro + High only) |

**Acceptance:** Importance and category stored once per canonical story; duplicates inherit via event id / canonical id.

**Status:** ✅ Done

---

### Sprint 4 — Sentiment & provider health

| Item | Description |
|------|-------------|
| Sentiment v1 | Positive / Negative / Neutral, rule-based lexicon, event-level |
| Provider health | Per-feed last success/failure, latency, item count; expose on health or admin API |
| UI (optional) | Small sentiment badge; internal/demo provider status strip |

**Acceptance:** No LLM in v1.1; sentiment tests with fixed headline fixtures.

**Status:** ✅ Done

---

## After v1.1 — Refinement lock (current)

### Engineering principle

> **Yeni bir özellik eklenmeden önce mevcut bir modülün eksikliğini gidermeli veya en az iki mevcut modülü birbirine daha iyi bağlamalıdır.**

1. Mevcut modülleri daha doğru mu çalıştırıyor?  
2. Kullanıcının karar vermesini kolaylaştırıyor mu?  
3. Mevcut veriyi daha anlamlı mı sunuyor?

Hayır → scope creep. Tercih: yeni sayfa değil; **mevcut veriyi daha doğru modellemek / daha iyi sunmak**.

### Refinement done / in code

| Item | Not |
|------|-----|
| Related Event Engine | Calendar feed üstü rule engine |
| Asset Intelligence | Thin read model — özet only (büyütülmez) |
| Market Status | Session helper — donduruldu |
| PriceFreshnessPolicy | Source → Capability → age bands |
| Intelligence summary | High stories count + latest high headline |
| News UI split | Feed = Importance; Detail = Coverage / Confidence / Reliability |
| Twelve Data ingest | Küçük batch, sıralı kanal, paylaşımlı rate gate (Basic kredi) |

### Documented only — not coded

| Item | Not |
|------|-----|
| **Alert v0** | Tek condition → tek notification; rule engine yok |
| Provider Observatory | Demo/DevOps; kullanıcı değeri düşük |
| Workers diagnostics | Internal last-run strip; mülakat güçlü, ürün değil |

### Explicit No

- Asset Intelligence’ı full page payload yapmak  
- Asset Graph / Event Bus  
- Historical / Holiday calendar ürünü  
- Macro Intelligence platformu / LLM  
- Yeni market data provider (önce mevcut source’u doğru modelle)

**Mülakat dili:** thin read model, BFF, freshness by capability, session helper — “Asset Intelligence Platform” değil.

---

### Explicitly deferred (post–v1.1 / v2)

| Item | Notes |
|------|--------|
| Alert v0 | See **After v1.1 — Refinement lock** (documented, not coded) |
| Observatory / Workers diagnostics | Documented only |
| Macro → affected assets | Rule pack; needs stable Macro category |
| LLM summaries / chat over news | Out of scope |
| Investing.com in-app body | External link / licensed feed only |
| Auth, indicators, OHLC, order book | See [README — Future roadmap (v2)](README.md#future-roadmap-v2) |

---

## Version summary

| Release | Name | Status |
|---------|------|--------|
| **v1.0** | Market Intelligence Platform | **Shipped** |
| **v1.1** | Financial News Intelligence | **Shipped** (Sprints 1–4) |
| **Now** | Refinement lock | Freshness / intelligence summary / news UI — no horizontal epics |
| **Later** | Alert v0 (narrow) | Documented in this file only |
| **v2** | Trading-adjacent & multi-user | Backlog (README) |

---

## Design principles

1. **Canonical first** — dedupe is a product feature, not just a DB constraint.  
2. **Enrich async** — do not slow RSS ingest.  
3. **Event-level metadata** — category, importance, sentiment attach to the story, not every copy.  
4. **Symbols are the join key** — portfolio, heatmap, and impact all use the same index.  
5. **Data engineering over LLM** — differentiation is pipeline quality, cache, and live UX.  
6. **Refine before expand** — fix/model/present existing data before new modules.

---

*Last updated: post–v1.1 refinement lock + Twelve Data credit-aware ingest.*
