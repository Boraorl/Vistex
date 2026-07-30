# Vistex roadmap

Where the project actually is, and what I’m deliberately not doing yet.

---

## Shipped

### v1.0 — Market shell
Live quotes (Finnhub / Twelve Data / CoinGecko), Redis + local history charts, SignalR, heatmap, asset pages, portfolio ledger + performance, RSS news ingest, Docker + CI.

### v1.1 — News that means something
Canonical stories (“also reported by”), symbol graph, category / importance / sentiment without an LLM, provider health. Details: [docs/V1.1_SPRINTS.md](docs/V1.1_SPRINTS.md).

### Since then (refinement, not a numbered sprint)
Stuff that connected modules that already existed:

- Calendar Watch for speeches (soft window, no fake “live”)
- Related-event scoring with currency gates (no more BOJ on a BTC-only book by accident)
- Portfolio **book impact** — `weight × relevance`, channels: direct / quote-macro / risk-beta
- Cross-page glue (symbols, news, calendar, heatmap impact)
- Honesty in the UI: freshness, connection mode, performance coverage, valuation disclosure
- News quality: tighter symbol matching, more feeds, better dedupe

Rule of thumb I try to follow: if a change doesn’t fix an existing module or bind two of them together, it’s probably scope creep.

---

## Not building right now

| Idea | Why not |
|------|---------|
| Auth / multi-user | Demo is a shared ledger on purpose |
| LLM summaries / chat | Want the pipeline solid first |
| OHLC / indicators / order book | Trading product, different project |
| Second market-data vendor | Fix modeling of the ones we have |
| Full “Asset Intelligence” page | Thin BFF summary is enough |
| Public deploy as-is | No auth; ingest locked in Production, but portfolio is still open |

Alert v0 and a tiny ops strip are written down as optional later — not coded.

---

## Maybe later (v2-ish)

Auth, personal books, richer charts, licensed news bodies, maybe alerts. Only after the current surface feels boringly reliable.

---

## Principles that stuck

1. Real data only — no fake fills on charts or P&L.
2. Canonical news first; enrichment async.
3. Symbols are the join key across portfolio, heatmap, and news.
4. Refine before expand.

---

*Updated after the book-impact / calendar-watch / news-quality pass.*
