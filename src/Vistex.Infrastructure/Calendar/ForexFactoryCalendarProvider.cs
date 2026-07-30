using System.Net.Http.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Vistex.Application.Calendar;
using Vistex.Application.Calendar.Dtos;
using Vistex.Application.Calendar.Interfaces;

namespace Vistex.Infrastructure.Calendar;

/// <summary>Reads ForexFactory's public "this week" calendar feed; cached briefly since values trickle in during the day.</summary>
public sealed class ForexFactoryCalendarProvider(
    HttpClient httpClient,
    IMemoryCache cache,
    ILogger<ForexFactoryCalendarProvider> logger) : IEconomicCalendarProvider
{
    private const string CacheKey = "econ-calendar:this-week:v5";
    private static readonly TimeSpan CacheTtl = TimeSpan.FromMinutes(10);

    public async Task<IReadOnlyList<EconomicEventDto>> GetThisWeekAsync(
        CancellationToken cancellationToken = default)
    {
        if (cache.TryGetValue<IReadOnlyList<EconomicEventDto>>(CacheKey, out var cached) && cached is not null)
        {
            return cached;
        }

        try
        {
            var raw = await httpClient.GetFromJsonAsync<List<FfEvent>>(
                "ff_calendar_thisweek.json", cancellationToken) ?? [];

            var events = new List<EconomicEventDto>(raw.Count);
            foreach (var e in raw)
            {
                if (string.IsNullOrWhiteSpace(e.Title) || string.IsNullOrWhiteSpace(e.Date))
                {
                    continue;
                }

                if (!DateTimeOffset.TryParse(e.Date, out var when))
                {
                    continue;
                }

                var title = e.Title.Trim();
                var currency = string.IsNullOrWhiteSpace(e.Country)
                    ? "—"
                    : e.Country.Trim().ToUpperInvariant();
                var impact = EconomicImpactNormalizer.Parse(e.Impact);
                var eventType = EconomicEventTypeClassifier.Classify(title);
                var forecast = NullIfBlank(e.Forecast);
                var previous = NullIfBlank(e.Previous);
                var actual = NullIfBlank(e.Actual);
                var surprise = EconomicSurpriseCalculator.Compare(actual, forecast);
                var id = EconomicOccurrenceId.Build(currency, eventType, when, title);
                var affected = EconomicEventTypeClassifier.InferAffectedSymbols(title, eventType);

                events.Add(new EconomicEventDto(
                    id,
                    when,
                    currency,
                    title,
                    impact,
                    eventType,
                    surprise,
                    forecast,
                    previous,
                    actual,
                    affected));
            }

            events.Sort((a, b) => a.When.CompareTo(b.When));

            IReadOnlyList<EconomicEventDto> result = events;
            cache.Set(CacheKey, result, CacheTtl);
            return result;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Failed to fetch economic calendar");
            return [];
        }
    }

    private static string? NullIfBlank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value;

    private sealed class FfEvent
    {
        [JsonPropertyName("title")]
        public string? Title { get; init; }

        // Feed field is named "country" but values are currency codes (USD, EUR, …).
        [JsonPropertyName("country")]
        public string? Country { get; init; }

        [JsonPropertyName("date")]
        public string? Date { get; init; }

        [JsonPropertyName("impact")]
        public string? Impact { get; init; }

        [JsonPropertyName("forecast")]
        public string? Forecast { get; init; }

        [JsonPropertyName("previous")]
        public string? Previous { get; init; }

        [JsonPropertyName("actual")]
        public string? Actual { get; init; }
    }
}
