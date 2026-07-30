# Vistex

Personal finance panel I built to learn how a real market stack fits together — live quotes, news, calendar, and a small portfolio ledger.

Not a brokerage. No auth, no orders. The point is architecture: Clean Architecture .NET API, Redis cache-aside, SignalR, Docker, and a Next.js UI that feels usable.

**Docs if you want depth:** [SYSTEM_DESIGN](docs/SYSTEM_DESIGN.md) · [ROADMAP](ROADMAP.md) · [V1.1 news sprints](docs/V1.1_SPRINTS.md) · [Calendar](docs/CALENDAR.md) · [Demo script](docs/DEMO.md)

---

## What works today

- **Markets** — US equities (Finnhub REST + WS), FX / BIST / commodities (Twelve Data), crypto (CoinGecko). SignalR push with REST polling fallback. Heatmap + per-asset pages with charts (local history first).
- **News** — multi-source RSS, dedupe / “also reported by”, symbol tags, category / importance / sentiment (rule-based, no LLM), provider health strip.
- **Calendar** — this week’s macro events, Watch for speeches when a stream exists, related events per symbol, and a **book impact** strip on Portfolio (weight × relevance, not “every high-impact print”).
- **Portfolio** — buy/sell ledger, P&L, performance ranges, allocation, TRY/USD/EUR reporting. Shared demo book (no accounts yet).

v1.0 shipped the market shell; v1.1 added news intelligence. Lately I’ve been tightening glue between those pieces instead of adding new surfaces.

---

## Stack

| Layer | Choice |
|-------|--------|
| API | .NET 8, Minimal APIs, SignalR, Serilog, Polly |
| Layout | Domain · Application · Infrastructure · Api |
| Data | PostgreSQL 16, Redis 7 |
| UI | Next.js 15, React 19, TypeScript |
| Run | Docker Compose + GitHub Actions CI |

---

## Quick start

```bash
git clone https://github.com/Boraorl/Vistex.git
cd Vistex
cp .env.example .env
```

Put real keys in `.env` (at least Finnhub + Twelve Data):

```bash
docker compose up --build
```

| | URL |
|--|-----|
| Panel | http://localhost:3000 |
| API | http://localhost:5080 |
| Health | http://localhost:5080/health |

Migrations run on API boot. Swagger shows up when you run the API in Development (`dotnet run`).

```bash
docker compose down       # stop
docker compose down -v    # stop + wipe DB/Redis volumes
```

### Keys

| Variable | Need it? | Used for |
|----------|----------|----------|
| `Finnhub__ApiKey` | Yes | US equities |
| `TwelveData__ApiKey` | Yes | FX, BIST, commodities (Basic plan is tight — ingest is paced on purpose) |
| `CoinGecko__ApiKey` | Optional | Higher crypto limits |
| `YouTube__ApiKey` | Optional | Calendar live lookup (daily search cap in config) |

Never commit `.env`. `.env.example` is empty placeholders only.

---

## Screenshots

| | |
|--|--|
| Home | ![Home](docs/screenshots/home.jpg) |
| Heatmap | ![Heatmap](docs/screenshots/heatmap.jpg) |
| Portfolio | ![Portfolio](docs/screenshots/portfolio.png) |
| Asset | ![Asset](docs/screenshots/asset.png) |
| News | ![News](docs/screenshots/news.png) |
| Calendar | ![Calendar](docs/screenshots/calendar.png) |

---

## Local dev (without full Compose for the apps)

```bash
docker compose up -d postgres redis
cp .env.example .env   # fill keys

dotnet run --project src/Vistex.Api

cd frontend && npm install && npm run dev
```

Tests:

```bash
dotnet test
cd frontend && npm run lint && npm run typecheck && npm run build
```

---

## Security notes (read before exposing ports)

This is a **local / demo** stack:

- **No auth.** Portfolio transactions are a shared ledger — fine on your machine, not for the public internet.
- **CORS** only allows `localhost:3000` / `127.0.0.1:3000`.
- **Manual ingest** (`POST /api/v1/market/ingest`, `POST /api/v1/news/ingest`) only works in **Development**. In Docker (`Production`) those routes 404; background workers do the refreshing so random callers can’t burn your API credits.
- Provider keys live in env / `.env`, not in source. Compose still publishes Postgres/Redis ports for convenience — don’t forward them on a VPS without a firewall and a real password.
- YouTube Data API calls are capped per day (`YouTube__MaxApiSearchesPerDay`).

If you fork this for anything public, add auth and lock down mutate endpoints first.

---

## Useful API surface

| Method | Path | Notes |
|--------|------|--------|
| GET | `/health` | Postgres + Redis |
| GET | `/api/v1/market/quotes` | Latest quotes |
| GET | `/api/v1/market/quotes/{symbol}/chart` | Chart series |
| GET | `/api/v1/news` | Filters: symbol, category, importance, sentiment |
| GET | `/api/v1/news/providers/health` | Per-RSS feed status |
| GET | `/api/v1/portfolio/summary` | Holdings + P&L |
| GET | `/api/v1/portfolio/related-calendar` | Book-ranked macro events |
| GET | `/api/v1/calendar/events` | This week |
| GET | `/api/v1/calendar/related/{symbol}` | Symbol-ranked events |
| GET | `/api/v1/calendar/live-stream` | Watch target + live probe |
| Hub | `/hubs/market` | Live quotes / news |

Fuller tables and cache/history notes are in [SYSTEM_DESIGN](docs/SYSTEM_DESIGN.md).

---

## What’s next

See [ROADMAP.md](ROADMAP.md). Short version: keep refining what exists (freshness, book relevance, news quality) before v2 ideas like auth, OHLC, or LLM features.

---

## License

MIT — [LICENSE](LICENSE).
