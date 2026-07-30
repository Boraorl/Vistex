# Vistex — A’dan Z’ye Sistem Tasarımı

Bu doküman Vistex’in **nasıl tasarlandığını ve uçtan uca nasıl çalıştığını** anlatır. README vitrindir; burası mühendislik brief’idir. Kodla çelişen bir şey görürsen kod kazanır.

İlgili derin dal dokümanları:

| Konu | Dosya |
|------|--------|
| Roadmap / No-list / principle | [../ROADMAP.md](../ROADMAP.md) |
| v1.1 News sprint changelog | [V1.1_SPRINTS.md](V1.1_SPRINTS.md) |
| Calendar (lite + polish A/B) | [CALENDAR.md](CALENDAR.md) |
| Demo script | [DEMO.md](DEMO.md) |
| Vitrin / quick start | [../README.md](../README.md) |

---

## 0) Ürün kimliği ve tasarım ilkeleri

**Vistex nedir?**  
Kişisel finance paneli: canlı piyasalar + haber zekâsı + portföy analitikleri. Brokerage / emir defteri / LLM chat ürünü değildir.

**v1.0 — Market Intelligence**  
Veriyi içeri al, cache’le, göster: quotes, heatmap, asset, portfolio, RSS aggregation.

**v1.1 — Financial News Intelligence**  
Haberi *çekmekten* *işlemeye*: canonical coverage, symbol graph, taxonomy, provider health. LLM yok; rule-based enrichment.

**Tasarım ilkeleri**

1. **Clean Architecture** — Domain saf; Application use-case; Infrastructure adapter; Api ince host.  
2. **Cache-aside** — Okuma yolu Redis → Postgres (veya provider); yazma yolu ingest → durable store → cache invalidate/merge.  
3. **Ledger as truth (Portfolio)** — Holding tablosu yok; pozisyonlar işlemlerden türetilir.  
4. **Canonical-first (News)** — Event kimliği = `DuplicateOfId == null` satır; duplicate’ler kanıt linki.  
5. **Lite yardımcı modüller** — Calendar bilinçli olarak “bu hafta ne var?” seviyesinde; TradingEconomics klonu değil.  
6. **Showcase-first** — Auth yok, tek paylaşımlı ledger; mülakat / staj vitrini.

---

## 1) Çözüm yapısı

```
Vistex.sln
├── Vistex.Domain          # Entity’ler (EF’ten bağımsız davranış)
├── Vistex.Application     # Interface, DTO, Options, domain servisleri
├── Vistex.Infrastructure  # EF/Npgsql, Redis, HTTP provider’lar, Polly
├── Vistex.Api             # Minimal API + SignalR + hosted workers (Compose’ta bu koşar)
├── Vistex.Worker          # Opsiyonel standalone ingest host (Compose’ta YOK)
├── Vistex.UnitTests
├── Vistex.IntegrationTests
└── frontend/              # Next.js 15 App Router
```

| Host | Giriş | Not |
|------|-------|-----|
| API | `src/Vistex.Api/Program.cs` | Production runtime; worker’lar burada |
| Worker | `src/Vistex.Worker/Program.cs` | Lokal alternatif ingest; compose kullanmaz |
| FE | `frontend/` | `NEXT_PUBLIC_API_BASE_URL` → API |

**API boot:** `.env` yükleme → Serilog → `AddApplication` + `AddInfrastructure` → migrate (Testing hariç) → CORS `localhost:3000` → endpoint map → health → Swagger (Dev).

**Zorunlu config (Infrastructure kayıt anında):** `Finnhub:ApiKey`, `TwelveData:ApiKey`. CoinGecko opsiyonel.

---

## 2) Runtime topolojisi (Docker)

`docker-compose.yml`:

| Servis | Port | Rol |
|--------|------|-----|
| `postgres` | 5432 | Durable state |
| `redis` | 6379 | Quote + chart cache |
| `api` | **5080** | REST, SignalR, ingest workers, migrate-on-boot |
| `frontend` | **3000** | Panel |

```text
Browser :3000
    │  REST + SignalR
    ▼
API :5080 ──► Redis
    │
    ├──► Postgres
    │
    └──► External APIs
           Finnhub · Twelve Data · CoinGecko · RSS · ForexFactory JSON
```

Health: `GET /health` → NpgSql + Redis. Compose API healthcheck buna bağlı; frontend API healthy olunca ayağa kalkar.

---

## 3) Veri modeli (Postgres)

| Tablo | Entity | Anlam |
|-------|--------|--------|
| `assets` | `Asset` | Katalog sembolleri (tip, isim, quote currency) |
| `price_quotes` | `PriceQuote` | Asset başına **tek** son fiyat satırı (upsert) |
| `price_history_points` | `PriceHistoryPoint` | 1 dakikalık close bucket `(Symbol, BucketStartUtc)` |
| `news_articles` | `NewsArticle` | Canonical + duplicate satırlar; taxonomy alanları |
| `news_article_symbols` | `NewsArticleSymbol` | Haber ↔ sembol linki + confidence |
| `news_provider_health` | `NewsProviderHealth` | Feed başına ops snapshot |
| `portfolio_transactions` | `PortfolioTransaction` | Buy/Sell ledger |

**Calendar tablosu yok** — haftalık feed memory-cache.

Migrations: EF Core; API boot’ta `MigrateAsync`.

---

## 4) Market data pipeline

### 4.1 Katalog

`AssetCatalog` — ~**185** sembol:

- 50 US equity (Finnhub)  
- 60 crypto (CoinGecko)  
- 30 FX TRY çaprazları (Twelve Data)  
- 30 BIST (Twelve Data)  
- 15 commodity (Twelve Data)  

Sync: `AssetSyncService.EnsureCatalogAssetsAsync` ingest öncesi/yanında.

### 4.2 Provider’lar (`IMarketPriceProvider`)

| Sınıf | Kanal |
|-------|--------|
| `FinnhubEquityProvider` | US equities REST |
| `CoinGeckoCryptoProvider` | Crypto |
| `TwelveDataForexProvider` | FX |
| `TwelveDataBistProvider` | BIST |
| `TwelveDataCommodityProvider` | Commodities |

Ek: `FinnhubProfileProvider` (asset fundamentals lite), `CoinGeckoChartProvider` (crypto chart), `YahooHistoryChartProvider` (equity/FX/BIST/commodity history — real closes only; no synthetic fills).

### 4.3 Ingest akışı

```text
IMarketPriceProvider.FetchAsync
        │
        ▼
MarketDataIngestionService
        │
        ├── PriceQuoteWriter → price_quotes (upsert)
        ├── PriceHistoryRecorder → price_history_points (dakika bucket)
        ├── RedisQuoteCache merge (vistex:market:quotes:latest)
        └── SignalR quotesUpdated
```

### 4.4 Hosted workers (API içinde)

| Worker | Ne yapar |
|--------|----------|
| `MarketDataRefreshWorker` | Kanal bazlı periyotlarla REST ingest (crypto hızlı, Twelve Data yavaş — kredi) |
| `FinnhubEquityStreamWorker` | Finnhub WebSocket tick → Redis merge (~1s) + SignalR + history |
| `PriceHistoryRetentionWorker` | **90 gün**den eski history sil |

Twelve Data Basic günlük kredi limiti yüzünden FX/BIST/commodity refresh dakikalar–saatler mertebesinde olabilir (bilinçli trade-off).

### 4.5 Okuma yolu

**Quotes (`QuoteService`):** Redis → miss ise `LatestQuoteReader` (Postgres).

**Charts (`ChartService`):**

1. Redis chart cache (`vistex:chart:{SYMBOL}:{days}`, ~10 dk)  
2. Lokal history yeterli coverage (≥ ~60%) → serve  
3. Crypto ise CoinGecko fallback  
4. Sparse local / null  

REST:

- `GET /api/v1/market/quotes`  
- `GET /api/v1/market/quotes/{symbol}/chart?days=`  
- `GET /api/v1/market/quotes/{symbol}/profile`  
- `POST /api/v1/market/ingest`

### 4.6 SignalR

- Hub: `/hubs/market`  
- `quotesUpdated` — `QuoteDto[]`  
- `newsUpdated` — `NewsArticleDto[]`  
- Frontend reconnect backoff; Strict Mode için delayed teardown  

### 4.7 Bilinen sınırlar

- OHLC mum / order book / RSI-MACD yok  
- Non-crypto chart soğuk başlangıçta history birikene kadar zayıf  
- Profile Finnhub-only lite  

---

## 5) Portfolio analytics

### 5.1 Model

Tek anonim ledger: `portfolio_transactions` (Buy/Sell, qty, price, fee, `ExecutedAt`, note).

**Average-cost:** `PortfolioService` işlemleri replay ederek pozisyon üretir. Oversell → eldeki miktara clamp (negatif pozisyon yok).

Holding tablosu **yok** → ledger tek kaynak.

### 5.2 FX

Baz para: **TRY | USD | EUR** (default TRY).

`FxCrossCalculator`: canlı/tarihsel **USDTRY** + **EURTRY** ile çapraz. Katalog fiyatları TRY veya USD.

Rate yoksa savunmacı fallback (1) — rapor bozulmasın diye; production’da FX çiftlerinin history’si kritik.

### 5.3 Summary & allocation

`GET /api/v1/portfolio/summary?baseCurrency=`

- Değer, invested, unrealized/realized P&L, best/worst/largest  
- Donut’lar FE’de: asset class / symbol / currency  

### 5.4 Performance

`GET /api/v1/portfolio/performance?range=&baseCurrency=`

`PortfolioPerformanceService`:

1. Ledger’ı zaman ekseninde replay  
2. Her noktada `price_history_points` (+ FX history) ile değerle  
3. Range: `1d` / `7d` / `30d` / `all` (bucket granularity değişir)  
4. Coverage: Empty | Full | Partial  

Fallback sırası (kodda): history → transaction price → earliest history → live quote.

### 5.5 CRUD

- `GET/POST /api/v1/portfolio/transactions`  
- `DELETE /api/v1/portfolio/transactions/{id}`  

### 5.6 Sınırlar

- Auth / multi-user yok  
- FIFO/tax lots yok  
- 90 günlük history retention performans kalitesini sınırlar  

---

## 6) News intelligence (v1.0 + v1.1)

### 6.1 Ingest

```text
RssFeedCatalog (12 feed)
        │
        ▼
RssNewsProvider  ──► per-feed NewsProviderHealth (Ok/Degraded/Down)
        │
        ▼
NewsIngestionService
        ├── URL normalize + unique NormalizedUrl
        ├── Title similarity vs recent canonical (window ~48h, threshold ~0.6)
        │     └── duplicate → DuplicateOfId = canonical.Id
        ├── Persist NewsArticle
        ├── Canonical yeni ise EnrichArticlesAsync (symbols + taxonomy)
        └── SignalR newsUpdated
```

Workers:

- `NewsRefreshWorker` (API, ≥30s)  
- `NewsSymbolEnrichmentWorker` (20s delay, ~2 dk, batch ≤80 — backfill confidence/symbols)  
- Opsiyonel `Vistex.Worker` NewsIngestionWorker  

### 6.2 Canonical coverage (Sprint 1)

- Canonical = `DuplicateOfId == null`  
- `NewsCoverageBuilder` → `sourceCount`, `alsoReportedBy[]`  
- Ayrı `NewsEvent` tablosu **yok** (bilinçli)  

### 6.3 Symbol graph (Sprint 2)

- `NewsArticleSymbol` (Ticker / Alias / Keyword + Confidence)  
- Kısa ticker’larda false-positive azaltımı (alias zorunluluğu)  
- API: `?symbol=`, `/by-symbols`, `/impact`  
- Asset related news + portfolio news backend-driven  

### 6.4 Taxonomy (Sprint 3–4 + follow-up)

Canonical satırda:

| Alan | Anlam |
|------|--------|
| `Category` | Macro / Equity / Crypto / FX / Commodity |
| `Importance` | High / Medium / Low (coverage + reliability + keywords) |
| `Sentiment` | Positive / Negative / Neutral (lexicon) |
| `*Confidence` | 0–1, yarın için saklanır |
| `SourceReliability` | Covering publisher max (katalog) |

Classifier: `NewsTaxonomyClassifier` + `NewsSourceReliabilityCatalog`.  
LLM yok.

### 6.5 Content scrape

- Lazy: `GET /news/{id}`  
- `ArticleContentFetcher` (kısa timeout, browser UA)  
- Skip: investing.com, wsj.com, marketwatch.com, ft.com  
- Soft-fail marker: tekrar scrape yok  
- Investing.com feed’den gizlenebilir / listelenmez  

### 6.6 API özeti

| Endpoint | Rol |
|----------|-----|
| `GET /api/v1/news` | Filtre: symbol, category, importance, sentiment |
| `GET /api/v1/news/headlines` | Multi-source / High bias |
| `GET /api/v1/news/{id}` | Detail + scrape |
| `GET /api/v1/news/by-symbols` | Portfolio |
| `GET /api/v1/news/impact` | 24h sembol sayıları |
| `GET /api/v1/news/providers/health` | Ops strip |
| `POST /api/v1/news/ingest` | Manuel |

### 6.7 Frontend

- `/news` — filtreler, badges, provider strip  
- `/news/[id]` — detail + also-reported  
- Live: SignalR + 30s poll (`MarketLiveProvider`)  
- Prefetch / detail cache  

Detaylı sprint notları: [V1.1_SPRINTS.md](V1.1_SPRINTS.md).

---

## 7) Economic Calendar (lite)

**Görev:** Bu haftanın makro takvimi. Intelligence platformu değil.

```text
nfs.faireconomy.media/ff_calendar_thisweek.json
        │
        ▼
ForexFactoryCalendarProvider
  - Impact normalize (enum)
  - EventType classify (wide enum; Unknown→Other)
  - Surprise Beat/Miss/Inline (actual vs forecast; yön iddiası yok)
  - Occurrence Id
  - IMemoryCache ~10 dk
        │
        ├─────────────────────────────┐
        ▼                             ▼
GET /calendar/events          RelevanceScoringEngine (ICalendarRelevanceRule[])
                                additive score + matchedRules
                                      ▼
                              GET /calendar/related/{symbol}
                                      ▼
/calendar                     Asset “Related events” card
```

**Persist yok.** Actual boşsa UI `—` gösterir — çoğu zaman **upstream** actual doldurmaz; bu Vistex bug’ı değildir. `Released` = saat geçti, actual geldi demek değil.

**Impact** = feed; **Relevance** = additive rules. `Unknown` EventType normal. Threshold: `Calendar:MinimumRelevance`.  
Out of scope: historical DB, news join, AI, TradingEconomics klonu.  
Detay: [CALENDAR.md](CALENDAR.md).

---

## 8) Frontend mimarisi

### Stack

Next.js 15 · React 19 · Tailwind 4 · SignalR client.

### Provider ağacı

```text
Theme → Preferences → MarketLiveProvider → GlobalSearch → SiteHeader → pages
```

`MarketLiveProvider`:

- SignalR `quotesUpdated` / `newsUpdated`  
- REST fallback: quotes ~5s, news ~30s  
- Module-level cache (hot reload / remount dayanıklılığı)  
- Quote merge by symbol  

Hooks: `useLiveQuotes`, `useLiveNews`.

### Rotalar

| Route | İçerik |
|-------|--------|
| `/` | Hero, headlines, summary, heatmap |
| `/forex` `/currencies` `/crypto` `/commodities` `/bist` | LiveMarketPage + QuoteTable |
| `/asset/[symbol]` | Chart, profile, related news, portfolio actions |
| `/news` `/news/[id]` | News intelligence |
| `/portfolio` | Ledger, summary, performance, donuts |
| `/calendar` | Macro calendar |

Global search (⌘K): client-side quotes + headlines.

Tema: dark/light persisted.

---

## 9) Caching özeti

| Veri | Katman | TTL / not |
|------|--------|-----------|
| Latest quotes | Redis `vistex:market:quotes:latest` | ~300s (config) |
| Chart payload | Redis `vistex:chart:…` | ~10 dk |
| News list | FE + SignalR; DB canonical | — |
| Calendar week | **IMemoryCache** (API process) | ~10 dk |
| Price history | Postgres minute buckets | 90 gün retention |

Multi-instance’ta calendar memory-cache paylaşılmaz (tek API replica varsayımı).

---

## 10) API haritası (özet)

```
/health
/hubs/market

/api/v1/market/quotes
/api/v1/market/quotes/{symbol}/chart
/api/v1/market/quotes/{symbol}/profile
/api/v1/market/ingest

/api/v1/news/...
/api/v1/portfolio/...
/api/v1/calendar/events
```

Swagger: Development’ta `/swagger`.

**Auth yok** — tüm endpoint’ler açık; portfolio paylaşımlı.

---

## 11) Ops, CI, kalite

- **CI** (`.github/workflows/ci.yml`): backend restore/build/test + frontend lint/typecheck/build  
- **Unit + Integration** testleri (xUnit)  
- **Serilog** console  
- **Polly** retry outbound HTTP  
- Migrate-on-boot  

Lokal: `.env` + `docker compose up -d --build` veya API+FE ayrı.

---

## 12) Bilinçli non-goal’lar

| Yapılmadı / yapılmayacak (yakın vadede) | Neden |
|------------------------------------------|--------|
| Auth / multi-user | Showcase scope |
| LLM news chat / AI prediction | “AI wrapper” algısından kaçınma |
| OHLC, indicators, order book | v2 brokerage alanı |
| Macro → affected assets | Ayrı epic |
| Calendar history / DB / news join | TradingEconomics maliyeti |
| Investing.com in-app body | 403 / policy |
| Ayrı NewsEvent tablosu | DuplicateOfId yeterli |

---

## 13) Modüller arası ilişkiler

```text
AssetCatalog ──────────────┐
     │                     │
     ▼                     ▼
 Market quotes      NewsSymbolCatalog
     │                     │
     ▼                     ▼
 Portfolio FX/value   NewsArticleSymbol
     │                     │
     └──── Asset page related news / portfolio news
           + GET /assets/{symbol}/intelligence (thin BFF)

Calendar ── related engine ── Asset page
Calendar ──(yok)── News join / market reaction
```

News Importance ile Calendar High Impact **aynı kavram değil**; biri haber event taxonomy, diğeri makro release takvimi.

`QuotedAt` freshness UI’da (Fresh / Delayed / Stale). Market session: `MarketScheduleService` (equity/BIST/crypto/FX lite).

---

## 14) Mülakat için tek sayfalık anlatım

1. **Clean Architecture + Docker** — tek komutla ayağa kalkan gerçek stack.  
2. **Market:** multi-provider ingest, Redis cache-aside, Finnhub WS, SignalR, lokal dakika history.  
3. **Portfolio:** ledger-as-truth, average-cost, multi-base FX, performance replay.  
4. **News intelligence:** RSS → dedupe → symbol graph → rule taxonomy → coverage UX → provider health.  
5. **Calendar:** lite makro görünüm; polish var, platform yok.  
6. **Ne bilerek yok:** auth, LLM, OHLC, calendar archive — scope disiplini.

---

## 15) Dosya girişi (hızlı navigasyon)

| Alan | Başlangıç dosyaları |
|------|---------------------|
| Boot | `Vistex.Api/Program.cs`, `Infrastructure/DependencyInjection.cs` |
| Market ingest | `Application/Market/Services/MarketDataIngestionService.cs` |
| Quotes/charts | `QuoteService.cs`, `ChartService.cs` |
| Portfolio | `PortfolioService.cs`, `PortfolioPerformanceService.cs` |
| News ingest | `NewsIngestionService.cs`, `RssNewsProvider.cs` |
| News enrich | `NewsSymbolEnrichmentService.cs`, `NewsTaxonomyClassifier.cs` |
| Calendar | `ForexFactoryCalendarProvider.cs`, `RelatedCalendarEngine.cs`, `CalendarPage.tsx`, `AssetDetailPage.tsx` |
| Asset snapshot | `AssetIntelligenceService.cs`, `MarketScheduleService.cs` |
| Live FE | `MarketLiveProvider.tsx`, `lib/api.ts` |

---

> **Tek cümle:** Vistex, Docker üzerinde koşan Clean Architecture bir market+portfolio paneli ile rule-based financial news intelligence pipeline’ını birleştirir; Calendar ve v2 brokerage özellikleri bilinçli olarak ince tutulur.
