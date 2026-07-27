"use client";

import Link from "next/link";
import { useSearchParams } from "next/navigation";
import { useCallback, useEffect, useMemo, useRef, useState } from "react";
import { AllocationDonut } from "@/components/AllocationDonut";
import { PageShell } from "@/components/PageShell";
import { PortfolioPerformanceChart } from "@/components/PortfolioPerformanceChart";
import { usePreferences } from "@/components/PreferencesProvider";
import { SymbolAutocomplete } from "@/components/SymbolAutocomplete";
import { useLiveQuotes } from "@/hooks/useLiveQuotes";
import type { PortfolioBaseCurrency } from "@/lib/preferences";
import {
  addPortfolioTransaction,
  deletePortfolioTransaction,
  fetchNewsBySymbols,
  fetchPortfolioSummary,
  fetchPortfolioTransactions,
} from "@/lib/api";
import { formatPercent, formatPrice, formatRelativeTime } from "@/lib/format";
import { prefetchNewsDetail } from "@/lib/newsDetailCache";
import type {
  NewsArticle,
  PortfolioHolding,
  PortfolioSummary,
  PortfolioTransaction,
  Quote,
  TransactionSide,
} from "@/lib/types";

const BASE_CURRENCIES: readonly PortfolioBaseCurrency[] = ["TRY", "USD", "EUR"];

const ASSET_TYPE_COLOR: Record<string, string> = {
  Equity: "#5b9df0",
  Bist: "#e8b84a",
  Forex: "#8fd6e0",
  Crypto: "#f0a35b",
  Commodity: "#9b8cf2",
};

const PALETTE = [
  "#5b9df0",
  "#e8b84a",
  "#8fd6e0",
  "#f0a35b",
  "#9b8cf2",
  "#e0729b",
  "#7bd88f",
  "#c9c9c9",
];

/** Stable color per allocation key — asset-class keys use the curated palette above;
 * symbol/currency keys (unbounded set) get a deterministic hash-based color instead. */
function colorForKey(key: string, overrides?: Record<string, string>): string {
  if (overrides?.[key]) {
    return overrides[key];
  }
  let hash = 0;
  for (let i = 0; i < key.length; i += 1) {
    hash = (hash * 31 + key.charCodeAt(i)) >>> 0;
  }
  return PALETTE[hash % PALETTE.length]!;
}

function tone(value: number | null): "up" | "down" | "flat" {
  if (value === null || Number.isNaN(value) || value === 0) {
    return "flat";
  }
  return value > 0 ? "up" : "down";
}

function formatSigned(value: number, currency: string): string {
  const sign = value > 0 ? "+" : "";
  return `${sign}${formatPrice(value, currency)}`;
}

/**
 * Chrome/Firefox change a focused `<input type="number">`'s value by one step when the
 * user scrolls the mouse wheel over it — even with `step="any"`. That's an easy, silent
 * way to turn an intended "150" into "149" (or worse) without the user noticing, since
 * scrolling the page while the cursor happens to be over the field is a completely
 * ordinary action. Blurring on wheel opts these fields out of that behavior; the wheel
 * event still scrolls the page normally, it just no longer touches the input's value.
 */
function preventScrollStep(e: React.WheelEvent<HTMLInputElement>): void {
  e.currentTarget.blur();
}

function toDateInputValue(iso: string): string {
  const d = new Date(iso);
  if (Number.isNaN(d.getTime())) {
    return "";
  }
  return d.toISOString().slice(0, 10);
}

type FormState = {
  symbol: string;
  side: TransactionSide;
  quantity: string;
  pricePerUnit: string;
  feeAmount: string;
  executedAt: string;
  note: string;
};

function emptyForm(): FormState {
  return {
    symbol: "",
    side: "Buy",
    quantity: "",
    pricePerUnit: "",
    feeAmount: "",
    executedAt: new Date().toISOString().slice(0, 10),
    note: "",
  };
}

/** Client-side fingerprint of live prices that affect portfolio totals (FX + holdings). */
function liveMarketsFingerprint(quotes: Quote[], holdingSymbols: readonly string[]): string {
  const symbols = new Set(holdingSymbols.map((s) => s.toUpperCase()));
  symbols.add("USDTRY");
  symbols.add("EURTRY");

  const parts: string[] = [];
  for (const sym of symbols) {
    const q = quotes.find((x) => x.symbol.toUpperCase() === sym);
    if (q) {
      parts.push(`${sym}:${q.price}:${q.quotedAt}`);
    }
  }
  parts.sort();
  return parts.join("|");
}

function CurrencySelector({
  value,
  onChange,
}: {
  value: PortfolioBaseCurrency;
  onChange: (currency: PortfolioBaseCurrency) => void;
}) {
  return (
    <div className="currency-selector" role="group" aria-label="Reporting currency">
      {BASE_CURRENCIES.map((currency) => (
        <button
          key={currency}
          type="button"
          className={
            currency === value
              ? "currency-selector__option currency-selector__option--active"
              : "currency-selector__option"
          }
          aria-pressed={currency === value}
          onClick={() => onChange(currency)}
        >
          {currency}
        </button>
      ))}
    </div>
  );
}

function SummaryCard({
  label,
  value,
  sub,
  subTone,
  href,
}: {
  label: string;
  value: string;
  sub?: string;
  subTone?: "up" | "down" | "flat";
  href?: string;
}) {
  const body = (
    <>
      <p className="summary-card__label">{label}</p>
      <p className="summary-card__value">{value}</p>
      {sub ? (
        <p className={`summary-card__sub change--${subTone ?? "flat"}`}>{sub}</p>
      ) : null}
    </>
  );

  if (href) {
    return (
      <Link href={href} className="summary-card summary-card--link">
        {body}
      </Link>
    );
  }

  return <div className="summary-card">{body}</div>;
}

function AllocationDonuts({
  summary,
}: {
  summary: PortfolioSummary;
}) {
  if (summary.holdingsCount === 0) {
    return null;
  }

  return (
    <section className="portfolio-allocation">
      <h2 className="portfolio-section-title">Allocation</h2>
      <div className="donut-grid">
        <AllocationDonut
          title="By asset class"
          slices={summary.allocationByClass}
          baseCurrency={summary.baseCurrency}
          formatValue={formatPrice}
          colorFor={(key) => colorForKey(key, ASSET_TYPE_COLOR)}
        />
        <AllocationDonut
          title="By asset"
          slices={summary.allocationByAsset}
          baseCurrency={summary.baseCurrency}
          formatValue={formatPrice}
          colorFor={(key) => colorForKey(key)}
        />
        <AllocationDonut
          title="By currency"
          slices={summary.allocationByCurrency}
          baseCurrency={summary.baseCurrency}
          formatValue={formatPrice}
          colorFor={(key) => colorForKey(key)}
        />
      </div>
    </section>
  );
}

function HoldingsTable({
  holdings,
  baseCurrency,
}: {
  holdings: PortfolioHolding[];
  baseCurrency: string;
}) {
  if (holdings.length === 0) {
    return (
      <p className="empty">
        No open positions yet. Add your first buy transaction below to start tracking.
      </p>
    );
  }

  return (
    <div className="table-wrap">
      <table className="quote-table holdings-table">
        <thead>
          <tr>
            <th>Symbol</th>
            <th className="num">Qty</th>
            <th className="num" title="What you paid per unit, averaged across all your buys (your own entered price — not a live quote)">
              Avg Cost (paid)
            </th>
            <th className="num" title="Live market price right now — will naturally differ from what you paid">
              Market Price
            </th>
            <th className="num">Value ({baseCurrency})</th>
            <th className="num">Unrealized</th>
            <th className="num">Day</th>
          </tr>
        </thead>
        <tbody>
          {holdings.map((h) => (
            <tr key={h.symbol}>
              <td>
                <Link href={`/asset/${h.symbol}`} className="symbol">
                  {h.symbol}
                </Link>
              </td>
              <td className="num price">{h.quantity}</td>
              <td className="num price">
                {formatPrice(h.averageCost, h.quoteCurrency)}
              </td>
              <td className="num price">
                {formatPrice(h.currentPrice, h.quoteCurrency)}
                {h.isPriceStale ? <span className="muted"> ⚠︎</span> : null}
              </td>
              <td className="num price">{formatPrice(h.marketValueBase, baseCurrency)}</td>
              <td className={`num change--${tone(h.unrealizedPnlBase)}`}>
                {formatSigned(h.unrealizedPnlBase, baseCurrency)}
                <br />
                <span className="muted">{formatPercent(h.unrealizedPnlPercent)}</span>
              </td>
              <td className={`num change--${tone(h.dayChangePercent)}`}>
                {formatPercent(h.dayChangePercent)}
              </td>
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  );
}

function TransactionsTable({
  transactions,
  onDelete,
  deletingId,
}: {
  transactions: PortfolioTransaction[];
  onDelete: (id: string) => void;
  deletingId: string | null;
}) {
  if (transactions.length === 0) {
    return <p className="empty">No transactions yet.</p>;
  }

  return (
    <div className="table-wrap">
      <table className="quote-table tx-table">
        <thead>
          <tr>
            <th>Date</th>
            <th>Symbol</th>
            <th>Side</th>
            <th className="num">Qty</th>
            <th className="num">Price</th>
            <th className="num">Fee</th>
            <th>Note</th>
            <th aria-hidden />
          </tr>
        </thead>
        <tbody>
          {transactions.map((t) => (
            <tr key={t.id}>
              <td className="muted">{toDateInputValue(t.executedAt)}</td>
              <td className="symbol">{t.symbol}</td>
              <td>
                <span
                  className={
                    t.side === "Buy"
                      ? "tx-side tx-side--buy"
                      : "tx-side tx-side--sell"
                  }
                >
                  {t.side}
                </span>
              </td>
              <td className="num price">{t.quantity}</td>
              <td className="num price">
                {formatPrice(t.pricePerUnit, t.quoteCurrency)}
              </td>
              <td className="num price">
                {t.feeAmount > 0 ? formatPrice(t.feeAmount, t.quoteCurrency) : "—"}
              </td>
              <td className="muted">{t.note ?? "—"}</td>
              <td className="num">
                <button
                  type="button"
                  className="tx-delete"
                  disabled={deletingId === t.id}
                  onClick={() => onDelete(t.id)}
                  aria-label={`Delete transaction ${t.symbol}`}
                >
                  {deletingId === t.id ? "…" : "✕"}
                </button>
              </td>
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  );
}

export function PortfolioPage() {
  const { quotes } = useLiveQuotes();
  const searchParams = useSearchParams();
  const { portfolioBaseCurrency, setPortfolioBaseCurrency } = usePreferences();
  const [summary, setSummary] = useState<PortfolioSummary | null>(null);
  const [transactions, setTransactions] = useState<PortfolioTransaction[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);

  const [formOpen, setFormOpen] = useState(false);
  const [form, setForm] = useState<FormState>(() => emptyForm());
  const [submitting, setSubmitting] = useState(false);
  const [formError, setFormError] = useState<string | null>(null);
  const [deletingId, setDeletingId] = useState<string | null>(null);
  const [portfolioNews, setPortfolioNews] = useState<NewsArticle[]>([]);

  const refresh = useCallback(async (options?: { silent?: boolean }) => {
    try {
      const [summaryData, txData] = await Promise.all([
        fetchPortfolioSummary(portfolioBaseCurrency),
        fetchPortfolioTransactions(),
      ]);
      setSummary(summaryData);
      setTransactions(txData);
      setError(null);
    } catch (err) {
      setError(err instanceof Error ? err.message : "Failed to load portfolio");
    } finally {
      if (!options?.silent) {
        setLoading(false);
      }
    }
  }, [portfolioBaseCurrency]);

  const holdingSymbols = useMemo(
    () => summary?.holdings.map((h) => h.symbol) ?? [],
    [summary?.holdings],
  );

  useEffect(() => {
    if (holdingSymbols.length === 0) {
      setPortfolioNews([]);
      return;
    }
    const controller = new AbortController();
    void fetchNewsBySymbols(holdingSymbols, 12, { signal: controller.signal })
      .then((data) => {
        if (!controller.signal.aborted) {
          setPortfolioNews(data);
        }
      })
      .catch(() => {
        if (!controller.signal.aborted) {
          setPortfolioNews([]);
        }
      });
    return () => controller.abort();
  }, [holdingSymbols]);

  const { bestPerformer, worstPerformer, largestPosition } = useMemo(() => {
    const holdings = summary?.holdings ?? [];
    const withDayChange = holdings.filter(
      (h): h is PortfolioHolding & { dayChangePercent: number } => h.dayChangePercent !== null,
    );

    return {
      bestPerformer:
        withDayChange.length >= 2
          ? withDayChange.reduce((a, b) => (b.dayChangePercent > a.dayChangePercent ? b : a))
          : null,
      worstPerformer:
        withDayChange.length >= 2
          ? withDayChange.reduce((a, b) => (b.dayChangePercent < a.dayChangePercent ? b : a))
          : null,
      largestPosition:
        holdings.length > 0
          ? [...holdings].sort((a, b) => b.marketValueBase - a.marketValueBase)[0]!
          : null,
    };
  }, [summary?.holdings]);

  const liveMarketsKey = useMemo(
    () => liveMarketsFingerprint(quotes, holdingSymbols),
    [quotes, holdingSymbols],
  );

  useEffect(() => {
    setLoading(true);
    void refresh();
    const id = window.setInterval(() => void refresh({ silent: true }), 60_000);
    return () => window.clearInterval(id);
  }, [refresh]);

  // "Add to Portfolio" deep link from the asset detail page (/portfolio?add=SYMBOL)
  // pre-fills and opens the transaction form once.
  const appliedAddParam = useRef(false);
  useEffect(() => {
    if (appliedAddParam.current) {
      return;
    }
    const add = searchParams.get("add");
    if (!add) {
      return;
    }
    appliedAddParam.current = true;
    setForm((f) => ({ ...f, symbol: add.toUpperCase() }));
    setFormOpen(true);
  }, [searchParams]);

  const prevLiveMarketsKey = useRef<string | null>(null);

  // Recompute portfolio totals when live FX or holding prices move (SignalR / poll).
  useEffect(() => {
    if (prevLiveMarketsKey.current === null) {
      prevLiveMarketsKey.current = liveMarketsKey;
      return;
    }
    if (prevLiveMarketsKey.current === liveMarketsKey) {
      return;
    }
    prevLiveMarketsKey.current = liveMarketsKey;
    const id = window.setTimeout(() => void refresh({ silent: true }), 700);
    return () => window.clearTimeout(id);
  }, [liveMarketsKey, refresh]);

  const symbolOptions = useMemo(
    () =>
      [...quotes]
        .sort((a, b) => a.symbol.localeCompare(b.symbol, "en", { sensitivity: "base" })),
    [quotes],
  );

  const handleSubmit = useCallback(
    async (e: React.FormEvent) => {
      e.preventDefault();
      setFormError(null);

      const symbol = form.symbol.trim().toUpperCase();
      const quantity = Number(form.quantity);
      const pricePerUnit = Number(form.pricePerUnit);
      const feeAmount = form.feeAmount.trim() === "" ? 0 : Number(form.feeAmount);

      if (!symbol) {
        setFormError("Pick a symbol.");
        return;
      }
      if (!Number.isFinite(quantity) || quantity <= 0) {
        setFormError("Quantity must be greater than zero.");
        return;
      }
      if (!Number.isFinite(pricePerUnit) || pricePerUnit <= 0) {
        setFormError("Price must be greater than zero.");
        return;
      }

      setSubmitting(true);
      try {
        await addPortfolioTransaction({
          symbol,
          side: form.side,
          quantity,
          pricePerUnit,
          feeAmount,
          executedAt: form.executedAt
            ? new Date(`${form.executedAt}T12:00:00Z`).toISOString()
            : undefined,
          note: form.note.trim() || undefined,
        });
        setForm(emptyForm());
        setFormOpen(false);
        await refresh();
      } catch (err) {
        setFormError(err instanceof Error ? err.message : "Failed to add transaction");
      } finally {
        setSubmitting(false);
      }
    },
    [form, refresh],
  );

  const handleDelete = useCallback(
    async (id: string) => {
      setDeletingId(id);
      try {
        await deletePortfolioTransaction(id);
        await refresh();
      } catch (err) {
        setError(err instanceof Error ? err.message : "Failed to delete transaction");
      } finally {
        setDeletingId(null);
      }
    },
    [refresh],
  );

  return (
    <PageShell
      title="Portfolio"
      toolbar={
        <div className="portfolio-toolbar">
          <CurrencySelector
            value={portfolioBaseCurrency}
            onChange={setPortfolioBaseCurrency}
          />
          <button
            type="button"
            className="btn-primary"
            onClick={() => setFormOpen((v) => !v)}
          >
            {formOpen ? "Cancel" : "+ Add transaction"}
          </button>
        </div>
      }
    >
      {error ? <p className="error-banner">{error}</p> : null}
      {loading ? <p className="empty">Loading portfolio…</p> : null}

      {!loading && summary ? (
        <>
          <div className="portfolio-summary-grid">
            <SummaryCard
              label={`Total value (${summary.baseCurrency})`}
              value={formatPrice(summary.totalMarketValue, summary.baseCurrency)}
              sub={
                summary.totalDayChangePercent !== null
                  ? `${formatSigned(summary.totalDayChangeValue, summary.baseCurrency)} today (${formatPercent(summary.totalDayChangePercent)})`
                  : undefined
              }
              subTone={tone(summary.totalDayChangePercent)}
            />
            <SummaryCard
              label="Invested"
              value={formatPrice(summary.totalCostBasis, summary.baseCurrency)}
              sub={`${summary.holdingsCount} open position${summary.holdingsCount === 1 ? "" : "s"}`}
            />
            <SummaryCard
              label="Unrealized P&L"
              value={formatSigned(summary.totalUnrealizedPnl, summary.baseCurrency)}
              sub={formatPercent(summary.totalUnrealizedPnlPercent)}
              subTone={tone(summary.totalUnrealizedPnl)}
            />
            <SummaryCard
              label="Realized P&L"
              value={formatSigned(summary.totalRealizedPnl, summary.baseCurrency)}
              sub="From closed positions"
              subTone={tone(summary.totalRealizedPnl)}
            />
            {bestPerformer ? (
              <SummaryCard
                label="Best performer today"
                value={bestPerformer.symbol}
                sub={formatPercent(bestPerformer.dayChangePercent)}
                subTone={tone(bestPerformer.dayChangePercent)}
                href={`/asset/${bestPerformer.symbol}`}
              />
            ) : null}
            {worstPerformer ? (
              <SummaryCard
                label="Worst performer today"
                value={worstPerformer.symbol}
                sub={formatPercent(worstPerformer.dayChangePercent)}
                subTone={tone(worstPerformer.dayChangePercent)}
                href={`/asset/${worstPerformer.symbol}`}
              />
            ) : null}
            {largestPosition ? (
              <SummaryCard
                label="Largest position"
                value={largestPosition.symbol}
                sub={formatPrice(largestPosition.marketValueBase, summary.baseCurrency)}
                href={`/asset/${largestPosition.symbol}`}
              />
            ) : null}
          </div>

          <PortfolioPerformanceChart
            baseCurrency={summary.baseCurrency}
            refreshKey={`${transactions.length}`}
          />

          <AllocationDonuts summary={summary} />

          {formOpen ? (
            <form className="tx-form" onSubmit={handleSubmit}>
              <div className="tx-form__grid">
                <label className="tx-form__field">
                  <span>Symbol</span>
                  <SymbolAutocomplete
                    id="portfolio-symbol"
                    options={symbolOptions}
                    value={form.symbol}
                    onChange={(symbol) => setForm((f) => ({ ...f, symbol }))}
                    placeholder="BTCUSD, THYAO, AAPL…"
                    required
                  />
                </label>

                <label className="tx-form__field">
                  <span>Side</span>
                  <select
                    value={form.side}
                    onChange={(e) =>
                      setForm((f) => ({ ...f, side: e.target.value as TransactionSide }))
                    }
                  >
                    <option value="Buy">Buy</option>
                    <option value="Sell">Sell</option>
                  </select>
                </label>

                <label className="tx-form__field">
                  <span>Quantity</span>
                  <input
                    type="number"
                    step="any"
                    min="0"
                    value={form.quantity}
                    onChange={(e) => setForm((f) => ({ ...f, quantity: e.target.value }))}
                    onWheel={preventScrollStep}
                    required
                  />
                </label>

                <label className="tx-form__field">
                  <span>Price / unit</span>
                  <input
                    type="number"
                    step="any"
                    min="0"
                    value={form.pricePerUnit}
                    onChange={(e) =>
                      setForm((f) => ({ ...f, pricePerUnit: e.target.value }))
                    }
                    onWheel={preventScrollStep}
                    required
                  />
                </label>

                <label className="tx-form__field">
                  <span>Fee (optional)</span>
                  <input
                    type="number"
                    step="any"
                    min="0"
                    value={form.feeAmount}
                    onChange={(e) => setForm((f) => ({ ...f, feeAmount: e.target.value }))}
                    onWheel={preventScrollStep}
                  />
                </label>

                <label className="tx-form__field">
                  <span>Date</span>
                  <input
                    type="date"
                    value={form.executedAt}
                    onChange={(e) =>
                      setForm((f) => ({ ...f, executedAt: e.target.value }))
                    }
                    required
                  />
                </label>

                <label className="tx-form__field tx-form__field--wide">
                  <span>Note (optional)</span>
                  <input
                    type="text"
                    maxLength={280}
                    value={form.note}
                    onChange={(e) => setForm((f) => ({ ...f, note: e.target.value }))}
                    placeholder="e.g. DCA buy"
                  />
                </label>
              </div>

              {formError ? <p className="error-banner">{formError}</p> : null}

              <div className="tx-form__actions">
                <button type="submit" className="btn-primary" disabled={submitting}>
                  {submitting ? "Saving…" : "Save transaction"}
                </button>
              </div>
            </form>
          ) : null}

          <section className="portfolio-holdings">
            <h2 className="portfolio-section-title">Holdings</h2>
            <HoldingsTable holdings={summary.holdings} baseCurrency={summary.baseCurrency} />
          </section>

          <section className="portfolio-news-section">
            <h2 className="portfolio-section-title">Portfolio news</h2>
            {portfolioNews.length === 0 ? (
              <p className="empty">
                No linked headlines for your holdings yet. Symbol extraction runs after news
                ingest.
              </p>
            ) : (
              <ul className="portfolio-news">
                {portfolioNews.map((article) => (
                  <li key={article.id}>
                    <Link
                      href={`/news/${article.id}`}
                      className="portfolio-news__item"
                      onPointerEnter={() => prefetchNewsDetail(article.id)}
                      onFocus={() => prefetchNewsDetail(article.id)}
                    >
                      <span className="portfolio-news__title">{article.title}</span>
                      <span className="portfolio-news__meta">
                        {article.source} · {formatRelativeTime(article.publishedAt)}
                      </span>
                    </Link>
                  </li>
                ))}
              </ul>
            )}
          </section>

          <section className="portfolio-transactions">
            <h2 className="portfolio-section-title">Transaction history</h2>
            <TransactionsTable
              transactions={transactions}
              onDelete={handleDelete}
              deletingId={deletingId}
            />
          </section>
        </>
      ) : null}
    </PageShell>
  );
}
