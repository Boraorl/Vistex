using Vistex.Application.Calendar.Dtos;
using Vistex.Application.Calendar.Interfaces;

namespace Vistex.Application.Calendar.Services;

/// <summary>Testing stub.</summary>
public sealed class NullEconomicCalendarProvider : IEconomicCalendarProvider
{
    public Task<IReadOnlyList<EconomicEventDto>> GetThisWeekAsync(CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<EconomicEventDto>>([]);
}
