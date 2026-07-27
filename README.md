# Vistex

**Live market dashboard · news aggregation · portfolio analytics**

Vistex is a full-stack personal finance platform for equities, BIST, FX, crypto, and commodities. It combines real-time market data, Redis caching, a local historical price store, SignalR live updates, and a Bloomberg / Yahoo Finance–style portfolio analytics screen.

Built as a **Clean Architecture .NET 8 API** with a **Next.js 15** panel — designed as a portfolio / internship showcase (architecture, caching, observability, Docker, CI), not a brokerage clone.

> **Status: v1.0 + v1.1 + refinement** — Market Intelligence, Financial News Intelligence (sprints 1–4), then calendar relevance / thin asset intelligence / price freshness.  
> **Docs:** [SYSTEM_DESIGN](docs/SYSTEM_DESIGN.md) · [ROADMAP](ROADMAP.md) · [V1.1_SPRINTS](docs/V1.1_SPRINTS.md) · [CALENDAR](docs/CALENDAR.md).

---

## Table of contents

- [Features](#features)
- [Tech stack](#tech-stack)
- [Architecture](#architecture)
- [System design (A–Z)](docs/SYSTEM_DESIGN.md)
- [Screenshots](#screenshots)
- [Demo walkthrough](#demo-walkthrough)
- [Quick start (Docker)](#quick-start-docker--recommended)
- [Local development](#local-development)
- [Environment variables](#environment-variables)
- [Navigation](#navigation)
- [API overview](#api-overview)
- [Caching strategy](#caching-strategy)
- [Historical price architecture](#historical-price-architecture)
- [Portfolio performance](#portfolio-performance)
- [Market sources](#market-sources)
- [CI/CD](#cicd)
- [Project structure](#project-structure)
- [Roadmap (v1.1)](ROADMAP.md)
- [Future roadmap (v2)](#future-roadmap-v2)
- [License](#license)

---

## Features

### Markets & live data
- Live quotes across **US equities** (Finnhub REST + WebSocket), **FX / BIST / commodities** (Twelve Data), **crypto** (CoinGecko)
- **SignalR** push to the panel with REST fallback polling
- **Market Heatmap** — filterable tiles colored by daily %, live flash, movers sort, click-through to asset pages
- Home layout: **Hero → Top news → Market summary → Heatmap**

### News & discovery
- Multi-source **RSS aggregation**, headline carousel, article detail with on-demand content extraction
- **Canonical coverage (v1.1 Sprint 1):** list/detail show `sourceCount` and **Also reported by** from title-linked duplicates (`DuplicateOfId`)
- **Symbol extraction (v1.1 Sprint 2):** `news_article_symbols` + `GET /news?symbol=` / `by-symbols` / `impact` — asset related news and portfolio news are backend-driven
- **Taxonomy (v1.1 Sprint 3–4):** category / importance / sentiment on canonical articles; `GET /news?category=&importance=&sentiment=`; per-feed `GET /news/providers/health`
- Hover **prefetch** + instant shell from list cache for snappier article opens
- **Global search** (⌘K / Ctrl+K) over live quotes and headlines (client-side)
- **Economic calendar** — ForexFactory feed + related-event scoring for a symbol (`GET /calendar/related/{symbol}`); countdown/status, filters, high-impact strip, beat/miss
- News list shows **Importance**; detail shows **Coverage / Confidence / Reliability** (not the same chips on both surfaces)

### Asset detail
- `/asset/{symbol}` — live price, watchlist toggle, add-to-portfolio
- Charts (local-first; crypto provider fallback), equity **fundamentals lite** (Finnhub)
- **Related news** — backend symbol index (`news_article_symbols`)
- **Related events** — calendar relevance engine (currency / commodity / equity rules)
- Thin **`GET /assets/{symbol}/intelligence`** summary (high-importance count + latest high headline) — not a full “intelligence platform” payload
- Quote **freshness** by source capability (Realtime / NearRealtime / Delayed / EndOfDay)

### Portfolio analytics
- Manual buy/sell ledger (average-cost method)
- Summary cards (value, invested, P&L, best / worst / largest)
- **Performance chart** (1D / 7D / 30D / All) via transaction replay + local history
- **Allocation donuts** (asset class / symbol / currency)
- Multi-currency reporting (**TRY / USD / EUR**) with live FX

### Product polish
- Dark / Light themes (persisted)
- Scroll-triggered reveals, responsive layouts, loading / empty / error states
- **Docker Compose**: API + Frontend + PostgreSQL + Redis in one command

---

## Tech stack

| Layer | Technology |
|-------|------------|
| API | .NET 8, ASP.NET Core Minimal APIs, SignalR, Serilog, Polly |
| Architecture | Clean Architecture (Domain · Application · Infrastructure · Api) |
| Database | PostgreSQL 16 + EF Core migrations |
| Cache | Redis 7 (quotes + chart cache-aside) |
| Workers | Hosted services in the API (market, news, Finnhub WS, history retention) |
| Frontend | Next.js 15 (App Router), React 19, TypeScript, CSS variables |
| CI | GitHub Actions |
| Containers | Docker Compose (multi-stage API + Next standalone frontend) |

---

## Architecture

```mermaid
flowchart LR
  Browser["Next.js Panel<br/>:3000"]
  API["Vistex.Api<br/>:5080"]
  PG[(PostgreSQL)]
  Redis[(Redis)]
  Providers["Providers<br/>Finnhub · Twelve Data · CoinGecko · RSS · ForexFactory"]

  Browser -->|"REST + SignalR"| API
  API --> PG
  API --> Redis
  API -->|"ingest / charts / news"| Providers
```

### Quote request flow

```mermaid
sequenceDiagram
  participant UI as Frontend
  participant API as Vistex.Api
  participant Cache as Redis
  participant DB as Postgres

  UI->>API: GET /api/v1/market/quotes
  API->>Cache: latest quotes
  alt cache hit
    Cache-->>API: QuoteDto[]
  else cache miss
    API->>DB: latest price_quotes
    DB-->>API: rows
    API->>Cache: warm cache
  end
  API-->>UI: { data: quotes }
  Note over UI,API: SignalR hub /hubs/market pushes updates
```

### Chart cache-aside flow

```mermaid
flowchart TD
  Req["GET /market/quotes/{symbol}/chart?days=N"] --> Redis{Redis chart cache?}
  Redis -->|HIT| Return[Return ChartResult]
  Redis -->|MISS| Local{Local 1-min history<br/>coverage OK?}
  Local -->|yes| Cache1[Store in Redis ~10 min] --> Return
  Local -->|no / sparse| Provider{External provider<br/>crypto today?}
  Provider -->|yes| Cache2[Store in Redis] --> Return
  Provider -->|no| Sparse{Any local points?}
  Sparse -->|yes| Cache3[Store sparse series] --> Return
  Sparse -->|no| Empty[404 / unavailable]
```

### Market data ingestion flow

```mermaid
flowchart LR
  W1[MarketDataRefreshWorker] --> Providers
  W2[FinnhubEquityStreamWorker] --> Providers
  Providers[Providers] --> Writer[PriceQuoteWriter]
  Writer --> PG[(Postgres upsert)]
  Writer --> RedisQ[Redis quote cache]
  Writer --> Hist[PriceHistoryRecorder<br/>1-min close buckets]
  Hist --> PG
  Writer --> Hub[SignalR MarketHub]
  Hub --> UI[Frontend]
```

### Portfolio performance flow

```mermaid
flowchart TD
  Req["GET /portfolio/performance?range&baseCurrency"] --> Ledger[Load transaction ledger]
  Ledger --> Replay[Replay quantities over time]
  Replay --> Hist[Local price / FX history]
  Hist --> Policy[PRICE_FALLBACK_POLICY<br/>history → tx price → live]
  Policy --> Buckets[Downsample<br/>1D 15m · 7D 1h · 30D/All daily]
  Buckets --> DTO[PortfolioPerformanceDto<br/>Coverage Full/Partial/Empty]
```

### News aggregation pipeline (v1.0)

```mermaid
flowchart LR
  Feeds[RSS catalog] --> Provider[RssNewsProvider]
  Provider --> Ingest[NewsIngestionService]
  Ingest --> Norm[URL normalize]
  Norm --> Dedupe[Title similarity<br/>DuplicateOfId]
  Dedupe --> PG[(Postgres news_articles)]
  Ingest --> Hub[SignalR newsUpdated]
  PG --> Reader[NewsReader]
  Reader --> REST["GET /api/v1/news"]
  Hub --> UI[Next.js panel]
  REST --> UI
  Detail["GET /news/id"] --> Scrape[Optional HTML extract<br/>allowlisted hosts]
  Scrape --> PG
```

v1.0 stores multi-source RSS with URL dedupe and title-based duplicate links. **v1.1** adds canonical coverage UI, symbol links, taxonomy (category/importance/sentiment), and per-feed provider health — see [ROADMAP.md](ROADMAP.md) and [docs/V1.1_SPRINTS.md](docs/V1.1_SPRINTS.md).

---

## Screenshots

Capture while the stack is running (`docker compose up`). Place files under `docs/screenshots/` (~1600px wide). See [docs/DEMO.md](docs/DEMO.md) for the walkthrough.

| Screen | Preview |
|--------|---------|
| Home | ![Home](docs/screenshots/home.jpg) |
| Heatmap | ![Heatmap](docs/screenshots/heatmap.jpg) |
| Portfolio | ![Portfolio](docs/screenshots/portfolio.png) |
| Asset | ![Asset](docs/screenshots/asset.png) |
| News | ![News](docs/screenshots/news.png) |
| Calendar | ![Calendar](docs/screenshots/calendar.png) |

Capture checklist: [docs/screenshots/README.md](docs/screenshots/README.md). Walkthrough: [docs/DEMO.md](docs/DEMO.md).

---

## Demo walkthrough

**3–5 minute interview script:** [docs/DEMO.md](docs/DEMO.md)

Order: Home → Heatmap → Asset → Portfolio → News → Calendar → `/health` + Docker/CI.

---

## Quick start (Docker — recommended)

```bash
git clone <your-repo-url> Vistex
cd Vistex
cp .env.example .env
```

Edit `.env` and set at least:

- `Finnhub__ApiKey` (required — US equities)
- `TwelveData__ApiKey` (required — FX / BIST / commodities)

Optional: `CoinGecko__ApiKey`

Then:

```bash
docker compose up --build
```

| Service | URL |
|---------|-----|
| Frontend | http://localhost:3000 |
| API | http://localhost:5080 |
| Health | http://localhost:5080/health |
| Swagger | available when API runs in Development (local `dotnet run`) |
| Postgres | `localhost:5432` |
| Redis | `localhost:6379` |

EF Core migrations apply automatically on API startup.

```bash
docker compose down          # stop
docker compose down -v       # stop + wipe volumes
```

**Infra only** (API/frontend on the host):

```bash
docker compose up -d postgres redis
```

---

## Local development

### Prerequisites

- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)
- [Node.js 20+](https://nodejs.org/)
- [Docker Desktop](https://www.docker.com/products/docker-desktop/) (Postgres + Redis)

### 1. Infrastructure + env

```bash
docker compose up -d postgres redis
cp .env.example .env
# set Finnhub__ApiKey and TwelveData__ApiKey
```

### 2. API

```bash
dotnet run --project src/Vistex.Api
```

- Health: http://localhost:5080/health  
- Swagger: http://localhost:5080/swagger  

### 3. Frontend

```bash
cd frontend
npm install
npm run dev
```

Panel: http://localhost:3000  
Default API base: `http://localhost:5080` (`NEXT_PUBLIC_API_BASE_URL`).

### 4. Tests & quality gates

```bash
# Backend
dotnet test

# Frontend
cd frontend
npm run lint
npm run typecheck
npm run build
```

---

## Environment variables

| Variable | Required | Description |
|----------|----------|-------------|
| `Finnhub__ApiKey` | Yes | US equities REST + WebSocket |
| `TwelveData__ApiKey` | Yes | FX, BIST, commodities |
| `CoinGecko__ApiKey` | No | Higher crypto rate limits |
| `ConnectionStrings__Postgres` | Auto in Docker | Postgres connection |
| `Redis__ConnectionString` | Auto in Docker | Redis endpoint |
| `NEXT_PUBLIC_API_BASE_URL` | No | Browser → API URL (default `http://localhost:5080`) |

Copy from `.env.example`. Never commit `.env`.

---

## Navigation

| Nav | Route | Content |
|-----|-------|---------|
| Home | `/` | Hero → top news → market summary → heatmap |
| Portfolio | `/portfolio` | Analytics + holdings + ledger |
| Forex | `/forex` | US equities (Finnhub) — label is legacy |
| BIST | `/bist` | BIST symbols |
| Currencies | `/currencies` | FX / TRY crosses |
| Crypto | `/crypto` | Crypto |
| Commodities | `/commodities` | Commodities |
| News | `/news` | Aggregated headlines |
| Calendar | `/calendar` | Macro calendar |

Symbol rows open `/asset/{symbol}`. **⌘K / Ctrl+K** opens global search.

---

## API overview

| Method | Path | Description |
|--------|------|-------------|
| GET | `/health` | Postgres + Redis health |
| GET | `/api/v1/market/quotes` | Latest quotes |
| GET | `/api/v1/market/quotes/{symbol}/chart?days=` | Chart series (`1/7/30/90/365`) |
| GET | `/api/v1/market/quotes/{symbol}/profile` | Equity fundamentals lite |
| POST | `/api/v1/market/ingest` | Trigger market ingestion |
| GET | `/api/v1/news` | Latest articles (`?symbol=` optional) |
| GET | `/api/v1/news/headlines` | Top headlines |
| GET | `/api/v1/news/by-symbols?symbols=` | News for multiple tickers (portfolio) |
| GET | `/api/v1/news/impact?hours=` | 24h symbol → article counts |
| GET | `/api/v1/news/{id}` | Article detail (extracts & caches body on first miss) |
| POST | `/api/v1/news/ingest` | Trigger news ingestion |
| GET | `/api/v1/portfolio/summary?baseCurrency=` | Summary + allocations |
| GET | `/api/v1/portfolio/performance?range=&baseCurrency=` | Value-over-time (`1d\|7d\|30d\|all`) |
| GET | `/api/v1/portfolio/transactions` | Ledger |
| POST | `/api/v1/portfolio/transactions` | Add buy/sell |
| DELETE | `/api/v1/portfolio/transactions/{id}` | Delete transaction |
| GET | `/api/v1/calendar/events` | Economic calendar |
| GET | `/api/v1/calendar/related/{symbol}` | Related macro events for a symbol |
| GET | `/api/v1/assets/{symbol}/intelligence` | Thin asset summary (news + market status) |
| GET | `/api/v1/news/providers/health` | Per-feed provider health |
| Hub | `/hubs/market` | SignalR quotes / news |

---

## Caching strategy

| Cache | Store | TTL / retention | Purpose |
|-------|-------|-----------------|---------|
| Latest quotes | Redis | ~5 min (worker refresh) | Hot path for quotes + SignalR |
| Chart series | Redis `chart:{symbol}:{days}` | ~10 min | Cache-aside around chart composition |
| Price history | Postgres `price_history_points` | 90 days | 1-minute close buckets |
| Article HTML | Postgres on news row | Until refreshed | Avoid re-fetching publisher pages |
| Equity profile | Memory cache | 24h | Finnhub profile2 |
| Economic calendar | Memory cache | ~10 min | ForexFactory feed |

Chart observability logs: `[Chart] Redis HIT/MISS`, `Local History HIT`, `Provider Fallback`.

---

## Historical price architecture

1. Ingestion / stream writes latest quotes and feeds `PriceHistoryRecorder`.
2. **1-minute buckets** — one close per `(symbol, minute)`; later ticks overwrite close.
3. Retention worker deletes buckets older than **90 days**.
4. `ChartService`: Redis → local history (if coverage is good) → external provider (crypto) → sparse local.
5. No fake OHLC / gap-repair in v1.0 — real data only.

---

## Portfolio performance

- Endpoint: `GET /api/v1/portfolio/performance?range=1d|7d|30d|all&baseCurrency=TRY|USD|EUR`
- Replays the transaction ledger against local history + FX crosses
- Downsampling: **1D → 15m**, **7D → 1h**, **30D / All → daily** (All uses available history only)
- Explicit **PRICE_FALLBACK_POLICY** (forward-fill history → ledger price → live) — documented in code
- Coverage: `Empty` / `Partial` / `Full` — no interpolated mock curves

---

## Market sources

| Channel | Provider | Cadence / notes | UI |
|---------|----------|-----------------|-----|
| US equities | Finnhub REST + WebSocket | Near-realtime | Forex nav → `/forex` |
| FX / TRY | Twelve Data | Credit-budgeted (~2.4h Basic) | Currencies |
| BIST | Twelve Data | Credit-budgeted (~2.4h Basic) | BIST |
| Commodities | Twelve Data | Credit-budgeted (~2.4h Basic) | Commodities |
| Crypto | CoinGecko | ~30s worker | Crypto |
| News | RSS catalog | Hosted refresh worker | News |
| Calendar | ForexFactory JSON | Memory cache ~10 min | Calendar |

Twelve Data channels run **sequentially** with small quote batches and a shared rate gate so Basic (800 credits/day, 8 req/min) is not burned by parallel retries. Portfolio FX conversion uses live **USDTRY** / **EURTRY** when available.

---

## CI/CD

Workflow: [`.github/workflows/ci.yml`](.github/workflows/ci.yml)

On push / pull request:

1. **Backend** — `dotnet restore` → Release build → unit tests → integration tests  
2. **Frontend** — `npm ci` → lint → typecheck → production build  

---

## Project structure

```
frontend/                     # Next.js panel (standalone Docker image)
src/
  Vistex.Domain/              # Entities, enums
  Vistex.Application/         # Use cases, DTOs, interfaces
  Vistex.Infrastructure/      # EF, Redis, providers, stores
  Vistex.Api/                 # HTTP, SignalR, hosted workers, Dockerfile
  Vistex.Worker/              # Optional standalone worker (API hosts workers by default)
tests/
  Vistex.UnitTests/
  Vistex.IntegrationTests/
docs/screenshots/             # Demo captures (optional)
.github/workflows/ci.yml
docker-compose.yml
.env.example
```

---

## Roadmap

Full detail: [ROADMAP.md](ROADMAP.md).

| Release | Status |
|---------|--------|
| **v1.0** Market Intelligence | Shipped |
| **v1.1** Financial News Intelligence (sprints 1–4) | Shipped |
| **Now** Refinement lock | Related events, thin asset intelligence, freshness policy, news UI split |
| **Later** Alert v0 / Observatory | Documented only in ROADMAP |
| **v2** Trading-adjacent & multi-user | Backlog below |

Principle: **refine before expand** — fix or connect existing modules before new surfaces.

---

## Future roadmap (v2)

Intentionally **out of** current scope (see [ROADMAP.md](ROADMAP.md)):

- AI predictions / assistants / LLM over news  
- Technical indicators (RSI, MACD, Bollinger, …)  
- Candlestick / OHLC charts, order book  
- Monte Carlo / scenario analysis, benchmark vs SPX  
- Auth / multi-user accounts  
- Full Asset Intelligence page, Asset Graph, holiday calendar product  

Focus stays on architecture demo: caching, historical storage, live UX, portfolio analytics, Docker, and CI.

---

## License

MIT — see [LICENSE](LICENSE).
