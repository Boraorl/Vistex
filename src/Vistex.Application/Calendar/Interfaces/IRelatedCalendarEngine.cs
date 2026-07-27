using Vistex.Application.Calendar.Dtos;

namespace Vistex.Application.Calendar.Interfaces;

/// <summary>
/// Rule-based Related Event Intelligence — ranks this-week calendar events for an asset.
/// Deterministic; no LLM / fake data.
/// </summary>
public interface IRelatedCalendarEngine
{
    Task<IReadOnlyList<RelatedEconomicEventDto>> GetRelatedAsync(
        string symbol,
        CancellationToken cancellationToken = default);
}
