using Vistex.Application.Calendar.Dtos;

namespace Vistex.Application.Calendar.Interfaces;

/// <summary>
/// This week's macro calendar (rate decisions, CPI, NFP, etc.) from a free,
/// no-key feed. Lite by design — no historical archive, no per-currency
/// subscriptions; enough to answer "what's moving markets this week".
/// </summary>
public interface IEconomicCalendarProvider
{
    Task<IReadOnlyList<EconomicEventDto>> GetThisWeekAsync(CancellationToken cancellationToken = default);
}
