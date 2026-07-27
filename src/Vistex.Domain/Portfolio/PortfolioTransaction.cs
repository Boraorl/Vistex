using Vistex.Domain.Common;
using Vistex.Domain.Market;

namespace Vistex.Domain.Portfolio;

/// <summary>
/// A single buy/sell lot entered by hand. Holdings, cost basis and realized P&amp;L are
/// derived from the full transaction ledger (average-cost method) rather than stored
/// directly — this is a personal tracker, not a brokerage feed, so the ledger is the
/// single source of truth and can be freely re-aggregated.
/// </summary>
public sealed class PortfolioTransaction : Entity
{
    public Guid AssetId { get; private set; }
    public Asset Asset { get; private set; } = null!;
    public TransactionSide Side { get; private set; }
    public decimal Quantity { get; private set; }
    public decimal PricePerUnit { get; private set; }
    public decimal FeeAmount { get; private set; }
    public DateTimeOffset ExecutedAt { get; private set; }
    public string? Note { get; private set; }

    private PortfolioTransaction()
    {
    }

    public static PortfolioTransaction Create(
        Guid assetId,
        TransactionSide side,
        decimal quantity,
        decimal pricePerUnit,
        decimal feeAmount,
        DateTimeOffset executedAt,
        string? note = null)
    {
        if (quantity <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(quantity), "Quantity must be greater than zero.");
        }

        if (pricePerUnit <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(pricePerUnit), "Price per unit must be greater than zero.");
        }

        if (feeAmount < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(feeAmount), "Fee cannot be negative.");
        }

        return new PortfolioTransaction
        {
            AssetId = assetId,
            Side = side,
            Quantity = quantity,
            PricePerUnit = pricePerUnit,
            FeeAmount = feeAmount,
            ExecutedAt = executedAt,
            Note = string.IsNullOrWhiteSpace(note) ? null : note.Trim()
        };
    }
}
