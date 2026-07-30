# Vistex — Economic Calendar (nasıl çalışıyor?)

Bu metin Vistex’teki **Economic Calendar** özelliğinin mevcut implementasyonunu anlatır. Amaç: ürün/mühendislik tartışması (ChatGPT veya review) için net bir brief.

---

## 1) Ürün amacı (ne işe yarıyor?)

Calendar, Vistex’te **bu haftanın makro ekonomik takvimini** gösterir:

- Faiz kararları, CPI, istihdam (NFP vb.), PMI gibi release’ler
- Ülke / para birimi etiketi
- Impact (High / Medium / Low)
- Forecast / Previous / Actual değerleri

Tasarım bilerek **lite**:

- Tarihsel arşiv yok
- Ülke aboneliği / filtre API’si yok (UI’da da gelişmiş filter yok)
- Auth yok
- Postgres’e persist edilmiyor
- Amaç: “Bu hafta piyasayı ne hareket ettirebilir?” sorusuna cevap

News intelligence pipeline’dan **bağımsız** bir özelliktir. Macro news taxonomy ile kavramsal bağ var ama **kod seviyesinde entegrasyon yok** (calendar event → news join yok).

---

## 2) Yüksek seviye mimari

```text
ForexFactory-compatible JSON feed (nfs.faireconomy.media)
        │
        ▼
ForexFactoryCalendarProvider  (Infrastructure)
  - HTTP GET
  - classify EventType + enrich DTO
  - IMemoryCache (~10 dk)
        │
        ├──────────────────────────────┐
        ▼                              ▼
GET /api/v1/calendar/events    RelatedCalendarEngine (Application)
  (full week list)               - class + currency + type scoring
        │                        - relevance ≥ 55, top 8
        ▼                              ▼
Next.js /calendar              GET /api/v1/calendar/related/{symbol}
                                 → Asset page “Related events” card
```

Katmanlar:

| Katman | Rol |
|--------|-----|
| Application | `IEconomicCalendarProvider`, `EconomicEventDto`, `IRelatedCalendarEngine`, classifier + relevance scorer, test için `NullEconomicCalendarProvider` |
| Infrastructure | `ForexFactoryCalendarProvider` (gerçek feed) |
| Api | `CalendarEndpoints` — ince controller |
| Frontend | `/calendar` + Asset detail Related events card |

Domain entity / EF table **yok**. Calendar state’i DB’de tutulmuyor.

---

## 3) Veri kaynağı

### Provider
`ForexFactoryCalendarProvider`

### HTTP
- Base URL: `https://nfs.faireconomy.media/`
- Relative path: `ff_calendar_thisweek.json`
- Timeout: 15s
- Polly retry policy (diğer outbound client’larla aynı DI pattern)
- User-Agent: `Vistex/1.0`
- **API key yok** — public “this week” feed

### Ham JSON alanları (feed)
`title`, `country`, `date`, `impact`, `forecast`, `previous`, `actual`

### Normalize edilen DTO
```csharp
EconomicEventDto(
  DateTimeOffset When,
  string Currency,          // feed field is "country" but values are USD/EUR/…
  string Title,
  EconomicImpact Impact,    // normalized High|Medium|Low
  string? Forecast,
  string? Previous,
  string? Actual
)
```

Parse kuralları:
- `title` veya `date` boşsa satır atlanır
- `date` parse edilemezse satır atlanır
- `currency` boşsa `"—"` (feed JSON alanı hâlâ `country`)
- `impact` → `EconomicImpactNormalizer` (High/Medium/Low)
- forecast/previous/actual blank → `null`
- Sonuç **zamana göre sort** edilir

### Hata davranışı
Feed fail olursa exception UI’ya fırlamaz: warning log + **boş liste** döner. Endpoint yine 200 OK.

---

## 4) Cache stratejisi

| Katman | Cache | TTL / interval | Neden |
|--------|--------|----------------|-------|
| API (`IMemoryCache`) | `econ-calendar:this-week` | **10 dakika** | Actual değerler gün içinde güncellenir; sürekli scrape etme |
| Frontend | yok (`cache: "no-store"`) | poll her **5 dakika** | Kullanıcı sayfadayken Actual’ların gelmesini yakalamak |

Önemli noktalar:
- Cache **process-local memory** (Redis değil). API replica çoğalırsa her instance kendi cache’ini tutar.
- Postgres / Redis calendar için kullanılmıyor.
- Cold start veya cache miss → outbound HTTP.

README cache tablosunda da: *Economic calendar | Memory cache | ~10 min | ForexFactory feed*.

---

## 5) API yüzeyi

```http
GET /api/v1/calendar/events
GET /api/v1/calendar/related/{symbol}
```

`/events` — bu haftanın tam listesi.

`/related/{symbol}` — **Related Event Intelligence Engine**: class-first + currency + event-type rule scoring.
- `Impact` = feed (High/Medium/Low)
- `Relevance` = engine 0–100 (threshold ≥ 55, top 8, upcoming/live only)
- Countdown yok (frontend `when` üzerinden)
- Equity / BIST / Index → boş liste
- Bilinmeyen symbol → boş liste

Swagger tag: `Calendar`.

Endpoint `/events` doğrudan `IEconomicCalendarProvider.GetThisWeekAsync` çağırır; `/related` `IRelatedCalendarEngine` kullanır.

---

## 6) DI / test wiring

### Production (Infrastructure DI)
```csharp
AddHttpClient<ForexFactoryCalendarProvider>(...)
AddTransient<IEconomicCalendarProvider>(→ ForexFactoryCalendarProvider)
```

### Application fallback
```csharp
TryAddSingleton<IEconomicCalendarProvider, NullEconomicCalendarProvider>();
```
`TryAdd*` sayesinde Infrastructure gerçek provider’ı register ederse null override edilmez. Testing / minimal host’ta outbound HTTP olmadan boş liste döner.

### Integration test
`GetCalendarEvents_ReturnsOk_WithEmptyDataset` — endpoint 200 + `"data"` içerir (test ortamında null provider ile boş dataset beklenir).

---

## 7) Frontend davranışı

Route: `/calendar` → `CalendarPage` (client component)

Akış:
1. Mount’ta `fetchEconomicCalendar()` → `GET /api/v1/calendar/events`
2. Her 5 dakikada bir yeniden fetch
3. Event’ler `toDateString()` ile **gün gruplarına** ayrılır
4. Tablo kolonları: Time, Ccy (country), Event, Impact, Forecast, Previous, Actual
5. Impact CSS: `high` / `medium` / `low`
6. Geçmiş event satırları `calendar-row--past` ile soluklaşır
7. Intro metni: “Free feed, updated every few minutes.”

SignalR / live hub **yok** — calendar realtime değil, poll + server memory cache.

Nav: `SiteHeader` içinde Calendar linki.

---

## 8) News ile ilişki (ve bilerek olmayanlar)

| Konu | Durum |
|------|--------|
| Aynı panelde makro bağlam | Evet (ürün olarak) |
| Calendar event → NewsArticle join | **Yok** |
| High-impact event → Importance boost | **Yok** |
| Calendar event → affected symbols | **Kısmi** — related engine’de optional `AffectedSymbols` (nadir title match); primary sinyal EventType + class + currency |
| Persist / archive | **Yok** |

Calendar page hâlâ standalone lite widget. Asset sayfasındaki **Related events** kartı currency-only strip yerine related API kullanır (FX / crypto / commodity).

---

## 9) Bilinçli sınırlar / teknik borç

1. **Üçüncü parti feed bağımlılığı** — `nfs.faireconomy.media` down/format değişirse calendar boşalır; graceful degrade var ama UX boş liste.
2. **Persist yok** — geçmiş haftalar, “actual vs forecast surprise” analytics yok.
3. **Timezone** — feed date string parse + browser `toLocaleTimeString`; kullanıcı TZ’sine göre gösterim, server’da normalize timezone policy yok.
4. **Crypto-native events** — classifier destekler (Halving / ETF); ForexFactory feed’de genellikle yok → garanti özellik değil.
5. **Redis yok** — multi-instance’ta cache paylaşımı yok (şu an Compose tek API replica).
6. **Related rules** — ilk rule pack (8–12 tip); genişletilebilir ama LLM / fake data yok.
7. **News/taxonomy entegrasyonu yok** — macro calendar ile macro news category ayrı dünyalar.

---

## 10) Locked polish roadmap — v1.0.x Calendar Polish

**Felsefe:** Veri platformuna çevirmeden UX’i güçlendir. Calendar = hızlı makro görünüm; intelligence News’te, analytics Portfolio’da.

Sonra **dondur**. Historical / DB / news join / AI yok (related asset engine hariç — rule-based).

### Sprint A — kesin (ucuz, yüksek getiri) ✅ Done

| # | Item | Not |
|---|------|-----|
| 1 | **Countdown** | Upcoming: `Starts in 1h 42m` · past: `Released 18m ago` — frontend only |
| 2 | **Last Updated** | Header: `Updated 2 minutes ago` — fetch timestamp |
| 3 | **Impact normalize** | Infrastructure → `EconomicImpact` enum (`High`/`Medium`/`Low`); FE string kıyaslamaz |
| 4 | **Currency rename** | DTO `Country` → `Currency` (doğruluk düzeltmesi) |
| 5 | **Client filters** | Impact + Currency chips — client-side |
| 6 | **Search** | Fed / CPI / GDP — client-side |
| 7 | **Event Status** | `Upcoming` · `Released` (+ soft `Just released` ~15 dk) — **YouTube ile karışmaz**; FE only |

### Calendar UX polish

| # | Item | Not |
|---|------|-----|
| 1 | **Day order** | Bugün + gelecek günler üstte; biten günler alta (`Earlier`) |
| 2 | **Live Watch** | Ayrı **broadcast** katmanı (aşağıya bak) |

### Event vs Broadcast (iki katman)

Takvim satırı her zaman event bilgisini gösterir. Watch ayrı bir aksiyon.

| Layer | Rozet / CTA | Kaynak |
|-------|-------------|--------|
| **Event** | `Upcoming` / `Released` (+ `Just released`) | FF `when` |
| **Broadcast** | `Watch` (`available`) · `Live · Watch` (`on_air`) | Eligibility + soft window + YouTube probe |

**Broadcast eligibility:** Speaks / press conference / FOMC press-style. **Hariç:** Monetary Policy Report/Summary, Bank Rate Votes, sayısal print’ler (`m/m`, `y/y`, …).

**Soft / sticky timing (defaults):**

| Param | Değer |
|-------|-------|
| Soft open | `when − 90 dk` (waiting room erken giriş OK) |
| Soft close candidate | `when + 3 saat` |
| Hard max | `when + 6 saat` (on-air değilse CTA kapanır) |
| Post-end grace | 15 dk |
| Sticky | `isLiveNow === true` → soft close aşılsa bile `on_air` |

**Resolve + probe:** official Fed/ECB/BoE channel → gerekirse channel live video → YouTube Data API `liveStreamingDetails` (veya HTML). Response: `isLiveNow`, `scheduledStart`, `resolvedAt`. Listeye bulk probe yok; satır CTA soft-window ile, modal açıkken / hafif background (max 3) probe.

**Persistence:** FE `localStorage` (`vistex:calendar-broadcast-v1`) occurrence id → embed + `lastOnAirAt`. Site kapanıp açılınca soft/sticky window içinde Watch geri gelir; probe doğrular.

### Sprint B — küçük intelligence ✅ Done

| # | Item | Not |
|---|------|-----|
| 1 | **Upcoming High Impact** strip | İnce şerit; tabloya inmeden kritik olay |
| 2 | **Event Type** | Rule-based: CPI, GDP, PMI, Employment, Rates, Housing, Retail — dar set |
| 3 | **Beat / Miss / Inline** | Actual vs Forecast; **Positive/Negative deme** (yön varlığa göre değişir) |
| 4 | **Sticky Today** | Pure polish |
| 5 | **Occurrence key** | `typeSlug + when` — React key / deep-link; series id değil |

### Explicitly out of scope

- Historical calendar, Calendar DB, analytics  
- News join / AI commentary  
- % surprise score / market reaction graphs  
- TradingEconomics klonu / ikinci Importance skoru  

### Related Event Intelligence (asset bridge) ✅

Currency-only strip yerine Application katmanında **additive rule engine**:

| Parça | Not |
|-------|-----|
| `ICalendarRelevanceRule` | FedRule, InflationRule, OilRule, CryptoRule, CurrencyMatch, HighImpact, … |
| `RelevanceScoringEngine` | Rule’ları dolaşır, puanları toplar (0–100 clamp) |
| `matchedRules` | Debug breakdown; `Calendar:IncludeScoreBreakdown` ile kapatılır |
| `Calendar:MinimumRelevance` | Varsayılan 55 — kod değiştirmeden ayarlanır |
| `GET /calendar/related/{symbol}` | top N (`MaxResults`), upcoming/live |
| Asset “Related events” card | title, impact, type, relevance, countdown (FE) |
| `EventType.Unknown` | Classifier miss — normal; CurrencyMatch ile düşük skor mümkün |

Provider sadece normalize DTO üretir; engine ForexFactory’ye bağımlı değildir.

---

## 11) Dosya haritası

| Dosya | Ne |
|-------|----|
| `src/Vistex.Application/Calendar/Interfaces/IEconomicCalendarProvider.cs` | Feed contract |
| `src/Vistex.Application/Calendar/Rules/*.cs` | Additive `ICalendarRelevanceRule` pack + scoring engine |
| `src/Vistex.Application/Calendar/Options/CalendarOptions.cs` | MinimumRelevance / MaxResults / IncludeScoreBreakdown |
| `src/Vistex.Application/Calendar/Interfaces/IRelatedCalendarEngine.cs` | Related ranking contract |
| `src/Vistex.Application/Calendar/Services/RelatedCalendarEngine.cs` | Engine |
| `src/Vistex.Application/Calendar/Dtos/EconomicEventDto.cs` | Week list DTO |
| `src/Vistex.Application/Calendar/Dtos/RelatedEconomicEventDto.cs` | Related DTO (+ Relevance, MatchedRules) |
| `src/Vistex.Application/Calendar/Services/NullEconomicCalendarProvider.cs` | Test/noop |
| `src/Vistex.Infrastructure/Calendar/ForexFactoryCalendarProvider.cs` | Feed + memory cache |
| `src/Vistex.Application/Calendar/Services/BroadcastEligibility.cs` | Watch CTA eligibility |
| `src/Vistex.Application/Calendar/Services/BroadcastWindow.cs` | Soft/sticky timing |
| `src/Vistex.Application/Calendar/Services/OfficialLiveChannelCatalog.cs` | Fed/ECB/BoE channel map |
| `src/Vistex.Infrastructure/Calendar/CalendarLiveStreamResolver.cs` | Resolve + live probe |
| `src/Vistex.Application/Calendar/Dtos/LiveStreamDto.cs` | Embed + `isLiveNow` |
| `src/Vistex.Api/Endpoints/CalendarEndpoints.cs` | REST |
| `frontend/src/app/calendar/page.tsx` | Route |
| `frontend/src/components/CalendarPage.tsx` | UI |
| `frontend/src/components/CalendarLiveWatchModal.tsx` | In-app player + waiting-room hint |
| `frontend/src/lib/liveWatch.ts` | FE eligibility / window / localStorage |
| `frontend/src/components/AssetDetailPage.tsx` | Related events card |
| `frontend/src/lib/api.ts` → `fetchEconomicCalendar` / `fetchRelatedCalendar` / `fetchCalendarLiveStream` | Client |

---

## 12) Tek cümlelik özet

> Vistex Calendar, ForexFactory-uyumlu ücretsiz “this week” feed’ini memory-cache’leyip `/calendar`’da gösteren lite bir makro takvimdir; asset sayfası için rule-based Related Event Engine (`/calendar/related/{symbol}`) class + currency + event-type ile relevance üretir — LLM/fake data ve TradingEconomics klonu yoktur.
