"use client";

import Link from "next/link";
import { useSearchParams } from "next/navigation";
import { useCallback, useEffect, useMemo, useRef, useState } from "react";
import { AllocationDonut } from "@/components/AllocationDonut";
import { PageShell } from "@/components/PageShell";
import { PortfolioPerformanceChart } from "@/components/PortfolioPerformanceChart";
import { usePreferences } from "@/components/PreferencesProvider";
import { SymbolAutocomplete } from "@/components/SymbolAutocomplete";
import { SymbolChips } from "@/components/SymbolChips";
import { useLiveQuotes } from "@/hooks/useLiveQuotes";
import type { PortfolioBaseCurrency } from "@/lib/preferences";
import {
  addPortfolioTransaction,
  deletePortfolioTransaction,
  fetchNewsBySymbols,
  fetchPortfolioBookCalendar,
  fetchPortfolioSummary,
  fetchPortfolioTransactions,
} from "@/lib/api";
import { formatMoney, formatPercent, formatPrice, formatRelativeTime } from "@/lib/format";
import { prefetchNewsDetail } from "@/lib/newsDetailCache";
import { formatTrTime } from "@/lib/trTime";
import type {
  BookRelatedEvent,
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

/** Stable color per allocation key — curated palette for asset classes, hash-based otherwise. */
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
  return `${sign}${formatMoney(value, currency)}`;
}

function MoneyFigure({
  amount,
  currency,
  signed = false,
}: {
  amount: number;
  currency: string;
  signed?: boolean;
}) {
  const abs = Math.abs(amount);
  const sign = amount < 0 ? "−" : signed && amount > 0 ? "+" : "";
  const num = new Intl.NumberFormat("en-US", {
    minimumFractionDigits: 2,
    maximumFractionDigits: 2,
  }).format(abs);

  return (
    <span className="money-figure">
      {sign ? <span className="money-figure__sign">{sign}</span> : null}
      <span className="money-figure__ccy">{currency}</span>
      <span className="money-figure__amt">{num}</span>
    </span>
  );
}

/** Blur on wheel to stop Chrome/Firefox silently stepping a focused number input on scroll. */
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
  money,
  sub,
  subTone,
  hint,
  href,
  variant,
}: {
  label: string;
  value?: string;
  money?: { amount: number; currency: string; signed?: boolean };
  sub?: string;
  subTone?: "up" | "down" | "flat";
  hint?: string;
  href?: string;
  variant?: "today" | "unrealized";
}) {
  const [flipped, setFlipped] = useState(false);
  const showInfo = Boolean(hint);

  const className = [
    "summary-card",
    href ? "summary-card--link" : "",
    variant === "today" ? "summary-card--today" : "",
    variant === "unrealized" ? "summary-card--unrealized" : "",
    flipped ? "summary-card--flipped" : "",
    showInfo ? "summary-card--flipable" : "",
  ]
    .filter(Boolean)
    .join(" ");

  const frontValue = money ? (
    <MoneyFigure amount={money.amount} currency={money.currency} signed={money.signed} />
  ) : (
    value
  );

  const front = (
    <div className="summary-card__face summary-card__face--front">
      <p className="summary-card__label">{label}</p>
      <p className="summary-card__value">{frontValue}</p>
      {sub ? (
        <p className={`summary-card__sub change--${subTone ?? "flat"}`}>{sub}</p>
      ) : null}
    </div>
  );

  const back = hint ? (
    <div className="summary-card__face summary-card__face--back">
      <p className="summary-card__label">{label}</p>
      <p className="summary-card__explain">{hint}</p>
    </div>
  ) : null;

  const infoBtn = showInfo ? (
    <button
      type="button"
      className="summary-card__info"
      aria-label={flipped ? "Hide explanation" : "Show explanation"}
      aria-pressed={flipped}
      onClick={(e) => {
        e.preventDefault();
        e.stopPropagation();
        setFlipped((v) => !v);
      }}
    >
      i
    </button>
  ) : null;

  const inner = (
    <>
      {infoBtn}
      <div className="summary-card__inner">
        {front}
        {back}
      </div>
    </>
  );

  if (href) {
    return (
      <Link href={href} className={className}>
        {inner}
      </Link>
    );
  }

  return <div className={className}>{inner}</div>;
}

/** Honest valuation line: base currency + live FX marks when relevant. */
function buildValuationDisclosure(
  summary: PortfolioSummary,
  quotes: Quote[],
): { text: string; partialMarks: number } {
  const base = summary.baseCurrency.toUpperCase();
  const partialMarks = summary.holdings.filter((h) => h.isPriceStale).length;
  const parts: string[] = [
    partialMarks > 0 ? "Priced with available quotes" : "Priced with live quotes",
    `base ${base}`,
  ];

  const quotePrice = (symbol: string) => {
    const q = quotes.find((x) => x.symbol.toUpperCase() === symbol);
    return q && Number.isFinite(q.price) ? q.price : null;
  };

  if (base === "TRY") {
    const usdtry = quotePrice("USDTRY");
    const eurtry = quotePrice("EURTRY");
    if (usdtry != null) parts.push(`USDTRY ${formatPrice(usdtry, "TRY")}`);
    if (eurtry != null) parts.push(`EURTRY ${formatPrice(eurtry, "TRY")}`);
  } else if (base === "USD") {
    const usdtry = quotePrice("USDTRY");
    if (usdtry != null && usdtry > 0) {
      parts.push(`USDTRY ${formatPrice(usdtry, "TRY")}`);
    }
  } else if (base === "EUR") {
    const eurtry = quotePrice("EURTRY");
    if (eurtry != null && eurtry > 0) {
      parts.push(`EURTRY ${formatPrice(eurtry, "TRY")}`);
    }
  }

  return { text: parts.join(" · "), partialMarks };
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
            <th className="num" title="Average price paid per unit across your buys">
              Avg Cost (paid)
            </th>
            <th className="num" title="Current live market price">
              Market Price
            </th>
            <th className="num">Value ({baseCurrency})</th>
            <th
              className="num"
              title="Since average cost — not the same as today's trading move"
            >
              Unrealized vs cost
            </th>
            <th className="num" title="Session / last print move vs prior close">
              Today
            </th>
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
                {h.isPriceStale ? (
                  <span
                    className="quote-fresh quote-fresh--stale"
                    title="No live quote — marked at average cost"
                  >
                    {" "}
                    Stale
                  </span>
                ) : null}
              </td>
              <td className="num price">{formatPrice(h.marketValueBase, baseCurrency)}</td>
              <td className={`num change--${tone(h.unrealizedPnlBase)}`}>
                {formatSigned(h.unrealizedPnlBase, baseCurrency)}
                <br />
                <span className="muted">{formatPercent(h.unrealizedPnlPercent)}</span>
              </td>
              <td className={`num change--${tone(h.dayChangePercent)}`}>
                {formatSigned(h.dayChangeValueBase, baseCurrency)}
                <br />
                <span className="muted">{formatPercent(h.dayChangePercent)}</span>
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
  onReuse,
}: {
  transactions: PortfolioTransaction[];
  onDelete: (id: string) => void;
  deletingId: string | null;
  onReuse: (tx: PortfolioTransaction) => void;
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
              <td>
                <Link href={`/asset/${t.symbol}`} className="symbol">
                  {t.symbol}
                </Link>
              </td>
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
              <td className="num tx-actions">
                <button
                  type="button"
                  className="tx-reuse"
                  onClick={() => onReuse(t)}
                  aria-label={`Reuse transaction ${t.symbol} in the form`}
                  title="Prefill form (add a new row — ledger has no edit)"
                >
                  Reuse
                </button>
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
  const [portfolioEvents, setPortfolioEvents] = useState<BookRelatedEvent[]>([]);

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

  useEffect(() => {
    if (holdingSymbols.length === 0) {
      setPortfolioEvents([]);
      return;
    }
    const controller = new AbortController();
    void fetchPortfolioBookCalendar(portfolioBaseCurrency, { signal: controller.signal })
      .then((data) => {
        if (!controller.signal.aborted) {
          setPortfolioEvents(data);
        }
      })
      .catch(() => {
        if (!controller.signal.aborted) {
          setPortfolioEvents([]);
        }
      });
    return () => controller.abort();
  }, [holdingSymbols, portfolioBaseCurrency, summary?.totalMarketValue]);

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

  // "Add to Portfolio" deep link (/portfolio?add=SYMBOL) pre-fills the form once.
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

  const handleReuseTransaction = useCallback((tx: PortfolioTransaction) => {
    setForm({
      symbol: tx.symbol,
      side: tx.side,
      quantity: String(tx.quantity),
      pricePerUnit: String(tx.pricePerUnit),
      feeAmount: tx.feeAmount > 0 ? String(tx.feeAmount) : "",
      executedAt: toDateInputValue(tx.executedAt) || new Date().toISOString().slice(0, 10),
      note: tx.note ?? "",
    });
    setFormOpen(true);
    setFormError(null);
  }, []);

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
              label={`Total value`}
              money={{ amount: summary.totalMarketValue, currency: summary.baseCurrency }}
              sub={
                summary.holdings.some((h) => h.isPriceStale)
                  ? `Partial marks · ${summary.holdings.filter((h) => h.isPriceStale).length} without live quote`
                  : undefined
              }
              subTone="flat"
            />
            <SummaryCard
              label="Today's move"
              money={{
                amount: summary.totalDayChangeValue,
                currency: summary.baseCurrency,
                signed: true,
              }}
              sub={
                summary.totalDayChangePercent !== null
                  ? formatPercent(summary.totalDayChangePercent)
                  : "No day marks yet"
              }
              subTone={tone(summary.totalDayChangePercent)}
              hint="Trading-day move from the last session marks — not profit versus what you paid."
              variant="today"
            />
            <SummaryCard
              label="Invested"
              money={{ amount: summary.totalCostBasis, currency: summary.baseCurrency }}
              sub={`${summary.holdingsCount} open position${summary.holdingsCount === 1 ? "" : "s"}`}
            />
            <SummaryCard
              label="Unrealized vs cost"
              money={{
                amount: summary.totalUnrealizedPnl,
                currency: summary.baseCurrency,
                signed: true,
              }}
              sub={formatPercent(summary.totalUnrealizedPnlPercent)}
              subTone={tone(summary.totalUnrealizedPnl)}
              hint="Open P&L versus average cost. Separate from today's session move."
              variant="unrealized"
            />
            <SummaryCard
              label="Realized P&L"
              money={{
                amount: summary.totalRealizedPnl,
                currency: summary.baseCurrency,
                signed: true,
              }}
              sub="Closed positions"
              subTone={tone(summary.totalRealizedPnl)}
            />
            {bestPerformer ? (
              <SummaryCard
                label="Best today"
                value={bestPerformer.symbol}
                sub={formatPercent(bestPerformer.dayChangePercent)}
                subTone={tone(bestPerformer.dayChangePercent)}
                href={`/asset/${bestPerformer.symbol}`}
              />
            ) : null}
            {worstPerformer ? (
              <SummaryCard
                label="Worst today"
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
                sub={formatMoney(largestPosition.marketValueBase, summary.baseCurrency)}
                href={`/asset/${largestPosition.symbol}`}
              />
            ) : null}
          </div>

          {(() => {
            const disclosure = buildValuationDisclosure(summary, quotes);
            return (
              <p className="portfolio-valuation">
                {disclosure.text}
                {disclosure.partialMarks > 0 ? (
                  <span className="portfolio-valuation__marks">
                    {" "}
                    · Partial marks ({disclosure.partialMarks})
                  </span>
                ) : null}
              </p>
            );
          })()}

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
                  <span>Research note (optional)</span>
                  <input
                    type="text"
                    maxLength={280}
                    value={form.note}
                    onChange={(e) => setForm((f) => ({ ...f, note: e.target.value }))}
                    placeholder="Why you bought/sold — thesis, catalyst, risk…"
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

          {portfolioEvents.length > 0 ? (
            <section className="portfolio-calendar-section">
              <h2 className="portfolio-section-title">
                This week for your book
                <Link href="/calendar" className="portfolio-section-link">
                  Full calendar
                </Link>
              </h2>
              <p className="portfolio-calendar__legend">
                Ranked by book impact (holding weight × asset relevance). Channels: direct ·
                quote-macro · risk-beta.
              </p>
              <ul className="portfolio-calendar">
                {portfolioEvents.map((event) => {
                  const hitSymbols = event.holdingHits.map((h) => h.symbol);
                  return (
                    <li key={event.id}>
                      <Link
                        href={`/calendar#${encodeURIComponent(event.id)}`}
                        className="portfolio-calendar__item"
                      >
                        <span className="portfolio-calendar__when">
                          {formatTrTime(event.when)}
                        </span>
                        <span className="portfolio-calendar__ccy">{event.currency}</span>
                        <span className="portfolio-calendar__title">{event.title}</span>
                        <span className="portfolio-calendar__impact">{event.impact}</span>
                        <span
                          className="portfolio-calendar__book"
                          title="Book impact · share of book with strong asset relevance"
                        >
                          book {event.bookImpact}
                          <span className="muted">
                            {" "}
                            · {event.coveredWeightPercent}% · {event.channel}
                          </span>
                        </span>
                      </Link>
                      {hitSymbols.length > 0 ? (
                        <SymbolChips
                          symbols={hitSymbols}
                          limit={4}
                          className="portfolio-calendar__symbols"
                        />
                      ) : null}
                    </li>
                  );
                })}
              </ul>
            </section>
          ) : null}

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
                  <li key={article.id} className="portfolio-news__row">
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
                    {article.symbols && article.symbols.length > 0 ? (
                      <SymbolChips
                        symbols={[
                          ...article.symbols.filter((s) =>
                            holdingSymbols.some((h) => h.toUpperCase() === s.toUpperCase()),
                          ),
                          ...article.symbols.filter(
                            (s) =>
                              !holdingSymbols.some((h) => h.toUpperCase() === s.toUpperCase()),
                          ),
                        ]}
                        limit={4}
                        className="portfolio-news__symbols"
                      />
                    ) : null}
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
              onReuse={handleReuseTransaction}
            />
          </section>
        </>
      ) : null}
    </PageShell>
  );
}
