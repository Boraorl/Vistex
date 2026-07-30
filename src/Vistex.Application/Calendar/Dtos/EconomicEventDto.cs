using System.Text.Json.Serialization;
using Vistex.Application.Calendar;

namespace Vistex.Application.Calendar.Dtos;

public sealed record EconomicEventDto(
    string Id,
    DateTimeOffset When,
    string Currency,
    string Title,
    [property: JsonConverter(typeof(JsonStringEnumConverter))] EconomicImpact Impact,
    [property: JsonConverter(typeof(JsonStringEnumConverter))] EconomicEventType EventType,
    [property: JsonConverter(typeof(JsonStringEnumConverter))] EconomicSurprise? Surprise,
    string? Forecast,
    string? Previous,
    string? Actual,
    IReadOnlyList<string>? AffectedSymbols = null);
