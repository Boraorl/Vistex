using Vistex.Domain.Common;

namespace Vistex.Domain.Market;

public sealed class PriceQuote : Entity
{
    public Guid AssetId { get; private set; }
    public Asset Asset { get; private set; } = null!;
    public decimal Price { get; private set; }
    public decimal? Change24h { get; private set; }
    public decimal? ChangePercent24h { get; private set; }
    public string Source { get; private set; } = string.Empty;
    public DateTimeOffset QuotedAt { get; private set; }

    private PriceQuote()
    {
    }

    public static PriceQuote Create(
        Guid assetId,
        decimal price,
        string source,
        DateTimeOffset quotedAt,
        decimal? change24h = null,
        decimal? changePercent24h = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(source);

        if (price <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(price), "Price must be greater than zero.");
        }

        return new PriceQuote
        {
            AssetId = assetId,
            Price = price,
            Change24h = change24h,
            ChangePercent24h = changePercent24h,
            Source = source.Trim(),
            QuotedAt = quotedAt
        };
    }

    /// <summary>
    /// Overwrites this row in place with a fresher reading for the same asset.
    /// One row per asset is kept — refresh cycles must not grow the table forever.
    /// </summary>
    public void UpdateQuote(
        decimal price,
        string source,
        DateTimeOffset quotedAt,
        decimal? change24h,
        decimal? changePercent24h)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(source);

        if (price <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(price), "Price must be greater than zero.");
        }

        Price = price;
        Change24h = change24h;
        ChangePercent24h = changePercent24h;
        Source = source.Trim();
        QuotedAt = quotedAt;
        Touch();
    }
}
