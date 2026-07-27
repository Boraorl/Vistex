using Vistex.Domain.Common;

namespace Vistex.Domain.Market;

/// <summary>
/// One aggregated close price per symbol per UTC minute. Intentionally lossy —
/// this is a chart-quality history, not a tick-by-tick ledger. A tick landing in
/// an existing minute overwrites the close instead of appending a new row, so the
/// table grows with (symbols × elapsed minutes), not with ingestion frequency.
/// </summary>
public sealed class PriceHistoryPoint : Entity
{
    public string Symbol { get; private set; } = string.Empty;
    public DateTimeOffset BucketStartUtc { get; private set; }
    public decimal ClosePrice { get; private set; }

    private PriceHistoryPoint()
    {
    }

    public static PriceHistoryPoint Create(string symbol, DateTimeOffset bucketStartUtc, decimal closePrice)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(symbol);

        if (closePrice <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(closePrice), "Close price must be greater than zero.");
        }

        return new PriceHistoryPoint
        {
            Symbol = symbol.Trim().ToUpperInvariant(),
            BucketStartUtc = bucketStartUtc,
            ClosePrice = closePrice
        };
    }

    /// <summary>Overwrites the close for this minute bucket with a fresher tick.</summary>
    public void UpdateClose(decimal closePrice)
    {
        if (closePrice <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(closePrice), "Close price must be greater than zero.");
        }

        ClosePrice = closePrice;
        Touch();
    }
}
