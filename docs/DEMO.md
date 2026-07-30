# Vistex — Demo walkthrough (3–5 minutes)

Use this script for interviews, mentors, or GitHub demo videos. Stack: `docker compose up --build` → http://localhost:3000

---

## 0. Setup (30s, before the call)

```bash
docker compose up --build -d
curl -sf http://localhost:5080/health
```

Open http://localhost:3000. Prefer **Dark** theme for screenshots/video.

---

## 1. Home — live connection trust (45–60s)

**Say:** Vistex is a market intelligence panel — live quotes, news, heatmap, portfolio — Clean Architecture .NET 8 + Next.js. You always see *how* data is arriving.

**Show:**

1. Sticky **connection status bar** under the nav: `Live` / `Polling` / `Reconnecting` + “Marks Xs ago”
2. Hero + ticker strip
3. Market summary meta: connection mode · rotation countdown (not a fake “always Live”)
4. Soft-fail banner only if a refresh fails while last-good quotes remain

**Talking points:** SignalR pushes quote/news updates; REST polling is the durable fallback. Redis cache-aside for latest quotes. Soft-fail keeps the panel usable without lying about freshness.

---

## 2. Heatmap → Asset freshness (45–60s)

**Show:**

1. Heatmap filters → click a tile → `/asset/{symbol}`
2. **Fresh / Delayed / Stale · age** chip (capability-aware thresholds)
3. Session chip when intelligence is present (`venue · Open/Closed`)
4. Chart (local-first history) + related news / calendar where applicable

**Talking points:** Freshness mirrors backend `PriceFreshnessPolicy`. Quote tables use the same chip language. No fake OHLC.

---

## 3. Portfolio analytics (60–75s)

**Show:** `/portfolio`

1. Summary cards (value, invested, P&L)
2. Performance chart (1D / 7D / 30D / All) + base currency TRY/USD/EUR
3. Holdings: **Stale** mark chip when price is not fresh (not a cryptic warning glyph)
4. Add a small buy (optional) for ledger + average-cost

**Talking points:** Performance is transaction replay + local history with an explicit Full/Partial/Empty coverage note.

---

## 4. News intelligence + feed health (45–60s)

**Show:** `/news`

1. Category / Importance / Sentiment filters (canonical enrichment)
2. Expand **Feed status** — per-RSS Ok / Degraded / Down, last success, latency, fail streak
3. Open an article → coverage (“Also reported by”) + taxonomy badges
4. Empty/error panels use shared status language (why empty, not a blank void)

**Talking points:** v1.1 news intelligence is rule-based (no LLM). Provider health is persisted per feed and already exposed by API — the UI makes ops trustable.

---

## 5. Calendar Watch (30–45s)

**Show:** `/calendar`

1. Times in **Turkey (UTC+3)**
2. Broadcast-eligible speeches: Watch / Live · Watch; document releases stay Released without Watch
3. Awaiting stream vs calendar slot (no false “Just released” while YouTube is still counting down)

**Talking points:** Event layer ≠ broadcast layer. Sticky live while `isLiveNow`; waiting room allowed early.

---

## 6. Ops close (30s)

**Show:**

- Footer: hub mode · News feed status · `API /health`
- http://localhost:5080/health
- One-command Docker (API + Frontend + Postgres + Redis), CI, EF migrate on boot

**Close line:** “Vistex is a shippable market intelligence demo with honest live/ops signals — refine before expand, no fabricated fills.”

---

## Screenshot checklist (optional)

- [ ] Connection status bar `Live` / `Polling`
- [ ] Asset Fresh/Delayed/Stale chip
- [ ] News Feed status expanded
- [ ] Calendar Watch + TR time
- [ ] Portfolio Stale mark + performance Partial note
- [ ] Footer trust links
