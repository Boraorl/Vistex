namespace Vistex.Application.Portfolio.Interfaces;

public interface IPortfolioBookCalendarService
{
    Task<IReadOnlyList<Dtos.BookRelatedEventDto>> GetBookRelatedAsync(
        string baseCurrency,
        CancellationToken cancellationToken = default);
}
