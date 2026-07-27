using Microsoft.Extensions.Logging;
using Vistex.Application.Market.Dtos;
using Vistex.Application.Market.Interfaces;
using Vistex.Application.Portfolio.Dtos;
using Vistex.Application.Portfolio.Interfaces;
using Vistex.Domain.Market;
using Vistex.Domain.Portfolio;

namespace Vistex.Application.Portfolio.Services;

/// <summary>
/// Builds the portfolio value-over-time curve by replaying the transaction ledger against
/// the local 1-minute historical price/FX cache (Sprint 1) — no new data platform, no fake
/// curve. See <see cref="ResolveValueAt"/> for the exact, single fallback policy used for
/// both asset prices and FX crosses when local history doesn't cover a bucket.
/// </summary>
public sealed class PortfolioPerformanceService(
    IPortfolioTransactionStore store,
    IPriceHistoryStore historyStore,
    IQuoteService quoteService,
    ILogger<PortfolioPerformanceService> logger) : IPortfolioPerformanceService
{
    private const string DefaultBaseCurrency = "TRY";
    private static readonly string[] SupportedRanges = ["1d", "7d", "30d", "all"];

    public async Task<PortfolioPerformanceDto> GetPerformanceAsync(
        string range,
        string? baseCurrency = null,
        CancellationToken cancellationToken = default)
    {
        var normalizedRange = (range ?? string.Empty).Trim().ToLowerInvariant();
        if (!SupportedRanges.Contains(normalizedRange))
        {
            throw new ArgumentException(
                $"Invalid range '{range}'. Expected one of: {string.Join(", ", SupportedRanges)}.",
                nameof(range));
        }

        var resolvedBaseCurrency = string.IsNullOrWhiteSpace(baseCurrency)
            ? DefaultBaseCurrency
            : baseCurrency.Trim().ToUpperInvariant();

        var transactions = await store.GetAllAsync(cancellationToken);
        if (transactions.Count == 0)
        {
            logger.LogInformation("[Performance] {Range} — no transactions yet", normalizedRange);
            return new PortfolioPerformanceDto(normalizedRange, resolvedBaseCurrency, "Empty", []);
        }

        var now = DateTimeOffset.UtcNow;
        var firstTxUtc = transactions.Min(t => t.ExecutedAt);
        var (requestedStart, bucketSize) = ResolveWindow(normalizedRange, now, firstTxUtc);

        // Can't show portfolio value before the portfolio existed — bump the window
        // forward to the first transaction and flag the curve as partial for that range.
        var ledgerBumped = requestedStart < firstTxUtc;
        var effectiveStart = ledgerBumped ? firstTxUtc : requestedStart;

        if (effectiveStart >= now)
        {
            return new PortfolioPerformanceDto(normalizedRange, resolvedBaseCurrency, "Empty", []);
        }

        var timelines = BuildQuantityTimelines(transactions);

        // Fetch a little before effectiveStart so the very first bucket can still
        // forward-fill from a real point recorded shortly before the window opened.
        var historyLookback = effectiveStart - TimeSpan.FromDays(2);
        var historyBySymbol = new Dictionary<string, IReadOnlyList<PriceHistoryPointDto>>(StringComparer.Ordinal);
        foreach (var symbol in timelines.Keys.Select(a => a.Symbol).Distinct())
        {
            historyBySymbol[symbol] = await historyStore.GetHistoryAsync(
                symbol, historyLookback, now, cancellationToken);
        }

        var usdTryHistory = await historyStore.GetHistoryAsync("USDTRY", historyLookback, now, cancellationToken);
        var eurTryHistory = await historyStore.GetHistoryAsync("EURTRY", historyLookback, now, cancellationToken);

        var liveQuotes = await quoteService.GetLatestQuotesAsync(cancellationToken);
        var liveBySymbol = liveQuotes.ToDictionary(
            q => q.Symbol.ToUpperInvariant(), q => q, StringComparer.Ordinal);

        var usedFallback = false;
        var points = new List<PortfolioPerformancePointDto>();

        foreach (var bucketTime in GenerateBuckets(effectiveStart, now, bucketSize))
        {
            var totalValue = 0m;

            foreach (var (asset, timeline) in timelines)
            {
                var quantity = QuantityAt(timeline, bucketTime);
                if (quantity <= 0m)
                {
                    continue;
                }

                var (price, priceFellBack) = ResolveValueAt(
                    historyBySymbol[asset.Symbol], timeline, asset.Symbol, bucketTime, liveBySymbol);

                var (fxRate, fxFellBack) = ResolveFxRateAt(
                    asset.QuoteCurrency, resolvedBaseCurrency, bucketTime,
                    usdTryHistory, eurTryHistory, liveBySymbol);

                usedFallback |= priceFellBack || fxFellBack;
                totalValue += quantity * price * fxRate;
            }

            points.Add(new PortfolioPerformancePointDto(bucketTime, Math.Round(totalValue, 2)));
        }

        var coverage = ledgerBumped || usedFallback ? "Partial" : "Full";
        logger.LogInformation(
            "[Performance] {Range} — {Points} points, coverage={Coverage}, since {Start:O}",
            normalizedRange, points.Count, coverage, effectiveStart);

        return new PortfolioPerformanceDto(normalizedRange, resolvedBaseCurrency, coverage, points);
    }

    /// <summary>
    /// Groups the ledger by asset and replays it chronologically into a
    /// (time, quantity-after, price) timeline per asset — quantity uses the same
    /// oversell-clamped logic as <see cref="PortfolioService.GetSummaryAsync"/> so a
    /// mis-entered sell can't push a position negative here either. The transaction
    /// price recorded at each step doubles as a real, causal price-fallback source
    /// (see <see cref="ResolveValueAt"/>) for periods before local history existed.
    /// </summary>
    private static Dictionary<Asset, List<(DateTimeOffset At, decimal QuantityAfter, decimal Price)>> BuildQuantityTimelines(
        IReadOnlyList<PortfolioTransaction> transactions)
    {
        var result = new Dictionary<Asset, List<(DateTimeOffset At, decimal QuantityAfter, decimal Price)>>();

        foreach (var group in transactions.GroupBy(t => t.AssetId))
        {
            var ordered = group.OrderBy(t => t.ExecutedAt).ToList();
            var asset = ordered[0].Asset;
            var quantity = 0m;
            var timeline = new List<(DateTimeOffset At, decimal QuantityAfter, decimal Price)>();

            foreach (var tx in ordered)
            {
                if (tx.Side == TransactionSide.Buy)
                {
                    quantity += tx.Quantity;
                }
                else
                {
                    quantity -= Math.Min(tx.Quantity, quantity);
                }

                timeline.Add((tx.ExecutedAt, quantity, tx.PricePerUnit));
            }

            result[asset] = timeline;
        }

        return result;
    }

    private static decimal QuantityAt(
        List<(DateTimeOffset At, decimal QuantityAfter, decimal Price)> timeline,
        DateTimeOffset at)
    {
        var quantity = 0m;
        foreach (var entry in timeline)
        {
            if (entry.At > at)
            {
                break;
            }
            quantity = entry.QuantityAfter;
        }
        return quantity;
    }

    /// <summary>
    /// PRICE_FALLBACK_POLICY — single, documented rule applied everywhere a price is
    /// needed for a bucket, in order of trust:
    ///   1. Local history bucket at/before <paramref name="at"/> (forward-fill) — real
    ///      market data, causally correct for that instant. The only tier that counts
    ///      as full, granular coverage.
    ///   2. The ledger's own last transaction price at/before <paramref name="at"/>
    ///      (forward-fill) — still a real, user-entered number, used only for the
    ///      stretch before local history started recording this symbol. Flagged as a
    ///      fallback because it flat-lines instead of tracking real market movement.
    ///   3. The earliest local history bucket overall, if <paramref name="at"/> predates
    ///      all recorded history (backward-fill) — real data, but not causally exact.
    ///   4. The current live quote, as an absolute last resort.
    /// Never fabricates a number: every branch returns something that was observed.
    /// Every branch except #1 flags <c>WasFallback</c> so the caller can mark the
    /// resulting curve's <see cref="PortfolioPerformanceDto.Coverage"/> as "Partial".
    /// </summary>
    private static (decimal Price, bool WasFallback) ResolveValueAt(
        IReadOnlyList<PriceHistoryPointDto> history,
        List<(DateTimeOffset At, decimal QuantityAfter, decimal Price)> txTimeline,
        string liveSymbol,
        DateTimeOffset at,
        Dictionary<string, QuoteDto> liveBySymbol)
    {
        PriceHistoryPointDto? lastHistory = null;
        foreach (var point in history)
        {
            if (point.BucketStartUtc > at)
            {
                break;
            }
            lastHistory = point;
        }
        if (lastHistory is not null)
        {
            return (lastHistory.ClosePrice, false);
        }

        decimal? lastTxPrice = null;
        foreach (var entry in txTimeline)
        {
            if (entry.At > at)
            {
                break;
            }
            lastTxPrice = entry.Price;
        }
        if (lastTxPrice is not null)
        {
            return (lastTxPrice.Value, true);
        }

        if (history.Count > 0)
        {
            return (history[0].ClosePrice, true);
        }

        if (liveBySymbol.TryGetValue(liveSymbol.ToUpperInvariant(), out var quote))
        {
            return (quote.Price, true);
        }

        return (0m, true);
    }

    /// <summary>
    /// Same PRICE_FALLBACK_POLICY, applied to the USDTRY/EURTRY crosses. Only resolves
    /// whichever cross(es) <see cref="FxCrossCalculator.ResolveRateToBase"/> will
    /// actually use for this currency pair — e.g. a TRY→USD conversion never touches
    /// EURTRY, so a missing/unavailable EURTRY history must not spuriously mark the
    /// point (and therefore the whole curve) as a fallback.
    /// </summary>
    private static (decimal Rate, bool WasFallback) ResolveFxRateAt(
        string quoteCurrency,
        string baseCurrency,
        DateTimeOffset at,
        IReadOnlyList<PriceHistoryPointDto> usdTryHistory,
        IReadOnlyList<PriceHistoryPointDto> eurTryHistory,
        Dictionary<string, QuoteDto> liveBySymbol)
    {
        if (quoteCurrency.Equals(baseCurrency, StringComparison.OrdinalIgnoreCase))
        {
            return (1m, false);
        }

        var quote = quoteCurrency.ToUpperInvariant();
        var target = baseCurrency.ToUpperInvariant();
        var noTx = new List<(DateTimeOffset At, decimal QuantityAfter, decimal Price)>();

        decimal? usdTry = null;
        decimal? eurTry = null;
        var wasFallback = false;

        if (quote == "USD" || target == "USD")
        {
            var (rate, fellBack) = ResolveValueAt(usdTryHistory, noTx, "USDTRY", at, liveBySymbol);
            usdTry = rate;
            wasFallback |= fellBack;
        }

        if (quote == "EUR" || target == "EUR")
        {
            var (rate, fellBack) = ResolveValueAt(eurTryHistory, noTx, "EURTRY", at, liveBySymbol);
            eurTry = rate;
            wasFallback |= fellBack;
        }

        var crossRate = FxCrossCalculator.ResolveRateToBase(quoteCurrency, baseCurrency, usdTry, eurTry);
        return (crossRate, wasFallback);
    }

    private static (DateTimeOffset Start, TimeSpan Bucket) ResolveWindow(
        string range, DateTimeOffset now, DateTimeOffset firstTxUtc)
    {
        return range switch
        {
            "1d" => (now.AddDays(-1), TimeSpan.FromMinutes(15)),
            "7d" => (now.AddDays(-7), TimeSpan.FromHours(1)),
            "30d" => (now.AddDays(-30), TimeSpan.FromDays(1)),
            "all" => (firstTxUtc, ResolveAllRangeBucket(now - firstTxUtc)),
            _ => throw new ArgumentOutOfRangeException(nameof(range), range, "Unsupported range."),
        };
    }

    private static TimeSpan ResolveAllRangeBucket(TimeSpan span)
        => span <= TimeSpan.FromDays(2) ? TimeSpan.FromHours(1) : TimeSpan.FromDays(1);

    private static IEnumerable<DateTimeOffset> GenerateBuckets(
        DateTimeOffset start, DateTimeOffset end, TimeSpan bucket)
    {
        var t = start;
        while (t < end)
        {
            yield return t;
            t += bucket;
        }
        yield return end;
    }
}
