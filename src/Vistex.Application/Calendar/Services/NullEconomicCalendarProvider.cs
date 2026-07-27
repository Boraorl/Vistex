using Vistex.Application.Calendar.Dtos;
using Vistex.Application.Calendar.Interfaces;

namespace Vistex.Application.Calendar.Services;

/// <summary>
/// No-op calendar provider for the "Testing" environment (no outbound HTTP).
/// Also lets minimal API resolve this parameter as a DI service instead of
/// (mis)inferring it as a request body, since the type must be registered
/// somewhere for <c>IServiceProviderIsService</c> to recognize it.
/// </summary>
public sealed class NullEconomicCalendarProvider : IEconomicCalendarProvider
{
    public Task<IReadOnlyList<EconomicEventDto>> GetThisWeekAsync(CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<EconomicEventDto>>([]);
}
