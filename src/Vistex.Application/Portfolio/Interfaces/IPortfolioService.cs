using Vistex.Application.Portfolio.Dtos;

namespace Vistex.Application.Portfolio.Interfaces;

public interface IPortfolioService
{
    /// <summary>
    /// Aggregates the transaction ledger and converts totals into <paramref name="baseCurrency"/>
    /// (one of "TRY", "USD", "EUR"). Defaults to "TRY" when not supplied.
    /// </summary>
    Task<PortfolioSummaryDto> GetSummaryAsync(
        string? baseCurrency = null,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<PortfolioTransactionDto>> GetTransactionsAsync(CancellationToken cancellationToken = default);

    Task<PortfolioTransactionDto> AddTransactionAsync(
        AddTransactionRequest request,
        CancellationToken cancellationToken = default);

    Task<bool> DeleteTransactionAsync(Guid id, CancellationToken cancellationToken = default);
}

public sealed record AddTransactionRequest(
    string Symbol,
    string Side,
    decimal Quantity,
    decimal PricePerUnit,
    decimal FeeAmount,
    DateTimeOffset ExecutedAt,
    string? Note);
