using Vistex.Application.Calendar.Dtos;

namespace Vistex.Application.Calendar.Interfaces;

public interface ICalendarLiveStreamResolver
{
    Task<LiveStreamDto?> ResolveAsync(
        string title,
        string? currency,
        string? eventType,
        CancellationToken cancellationToken = default);
}
