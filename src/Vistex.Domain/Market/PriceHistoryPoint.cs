using Vistex.Domain.Common;

namespace Vistex.Domain.Market;

/// <summary>One close price per symbol per UTC minute (last tick wins).</summary>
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
