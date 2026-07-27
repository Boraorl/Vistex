# Vistex v1.0 — Demo walkthrough (3–5 minutes)

Use this script for interviews, mentors, or GitHub demo videos. Stack: `docker compose up --build` → http://localhost:3000

---

## 0. Setup (30s, before the call)

```bash
docker compose up --build -d
curl -sf http://localhost:5080/health
```

Open http://localhost:3000. Prefer **Dark** theme for screenshots/video.

---

## 1. Home — live panel (45–60s)

**Say:** Vistex is a market intelligence panel: live quotes, news, heatmap, portfolio — Clean Architecture .NET 8 + Next.js.

**Show:**

1. Hero + ticker strip (live prices)
2. Top news carousel (multi-source RSS)
3. Market summary strip
4. Heatmap below

**Talking points:** SignalR pushes quote updates; REST polling is the fallback. Redis cache-aside for latest quotes.

---

## 2. Heatmap → Asset (45–60s)

**Show:**

1. Heatmap filters (asset class / movers)
2. Click a green/red tile → `/asset/{symbol}`
3. Live price, chart (local-first history), watchlist / add-to-portfolio
4. Related coverage (v1.0: client-side title/alias match)

**Talking points:** Charts prefer Postgres 1-minute history; crypto can fall back to provider. No fake OHLC.

---

## 3. Portfolio analytics (60–75s)

**Show:** `/portfolio`

1. Summary cards (value, invested, P&L)
2. Performance chart (1D / 7D / 30D / All) + base currency TRY/USD/EUR
3. Allocation donuts
4. Add a small buy (optional) to show ledger + average-cost

**Talking points:** Performance is transaction replay + local history with an explicit fallback policy (history → tx price → live). Coverage Full/Partial/Empty is returned honestly.

---

## 4. News + Calendar (45s)

**Show:** `/news` then `/calendar`

1. Aggregated RSS list (publisher policy: blocked scrapers don’t fake full text)
2. Open an article → summary / body when available + “Open original”
3. Calendar: this week’s macro events (server-cached)

**Talking points:** v1.0 = **news aggregation**. Canonical “Also reported by” / symbol intelligence is **v1.1** ([ROADMAP.md](../ROADMAP.md)).

---

## 5. Ops close (30s)

**Show briefly:**

- http://localhost:5080/health
- Mention: one-command Docker (API + Frontend + Postgres + Redis), GitHub Actions CI, EF migrate on boot

**Close line:** “v1.0 is a shippable market intelligence demo. v1.1 is a separate Financial News Intelligence track — documented, not bolted onto this release.”

---

## Optional deep-dives (if asked)

| Topic | Point to |
|-------|----------|
| Clean Architecture | `src/Vistex.{Domain,Application,Infrastructure,Api}` |
| Cache | README “Caching strategy” + chart cache-aside diagram |
| History | `PriceHistoryRecorder`, retention worker |
| News ingest | `NewsRefreshWorker` → RSS → URL normalize → title dedupe → Postgres |
| Tests | `dotnet test` unit + integration |

---

## Screenshot checklist

- `home.jpg` / `heatmap.jpg`, `portfolio.png`, `asset.png`, `news.png`, `calendar.png`

