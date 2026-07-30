using System.Text.Json.Serialization;
using Vistex.Application.Calendar;

namespace Vistex.Application.Portfolio.Dtos;

public sealed record BookHoldingHitDto(
    string Symbol,
    int Relevance,
    decimal WeightPercent);

/// <summary>
/// Calendar event ranked for the whole portfolio book.
/// BookImpact = Σ (weight_h × relevance_h); CoveredWeight = Σ weight where relevance ≥ threshold.
/// </summary>
public sealed record BookRelatedEventDto(
    string Id,
    DateTimeOffset When,
    string Currency,
    string Title,
    [property: JsonConverter(typeof(JsonStringEnumConverter))] EconomicImpact Impact,
    [property: JsonConverter(typeof(JsonStringEnumConverter))] EconomicEventType EventType,
    int BookImpact,
    decimal CoveredWeightPercent,
    string Channel,
    IReadOnlyList<BookHoldingHitDto> HoldingHits,
    IReadOnlyList<string>? AffectedSymbols,
    string? Forecast,
    string? Previous,
    string? Actual);
