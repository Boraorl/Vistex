using System.Text.Json.Serialization;
using Vistex.Application.Calendar;

namespace Vistex.Application.Calendar.Dtos;

/// <summary>
/// Calendar event ranked for a specific asset. Impact = feed; Relevance = rule engine (0–100).
/// Countdown is frontend-only — API returns <see cref="When"/> only.
/// <see cref="MatchedRules"/> is optional debug breakdown (see CalendarOptions.IncludeScoreBreakdown).
/// </summary>
public sealed record RelatedEconomicEventDto(
    string Id,
    DateTimeOffset When,
    string Currency,
    string Title,
    [property: JsonConverter(typeof(JsonStringEnumConverter))] EconomicImpact Impact,
    [property: JsonConverter(typeof(JsonStringEnumConverter))] EconomicEventType EventType,
    int Relevance,
    [property: JsonConverter(typeof(JsonStringEnumConverter))] EconomicSurprise? Surprise,
    string? Forecast,
    string? Previous,
    string? Actual,
    IReadOnlyList<string>? AffectedSymbols,
    IReadOnlyList<string>? MatchedRules);
