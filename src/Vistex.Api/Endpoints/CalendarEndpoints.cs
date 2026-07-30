using Vistex.Application.Calendar.Interfaces;

namespace Vistex.Api.Endpoints;

public static class CalendarEndpoints
{
    public static RouteGroupBuilder MapCalendarEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/v1/calendar")
            .WithTags("Calendar");

        group.MapGet("/events", async (
                IEconomicCalendarProvider provider,
                CancellationToken cancellationToken) =>
            {
                var events = await provider.GetThisWeekAsync(cancellationToken);
                return Results.Ok(new { data = events });
            })
            .WithName("GetEconomicCalendar")
            .WithOpenApi()
            .Produces(StatusCodes.Status200OK);

        group.MapGet("/related/{symbol}", async (
                string symbol,
                IRelatedCalendarEngine engine,
                CancellationToken cancellationToken) =>
            {
                var events = await engine.GetRelatedAsync(symbol, cancellationToken);
                return Results.Ok(new { data = events });
            })
            .WithName("GetRelatedEconomicCalendar")
            .WithOpenApi()
            .Produces(StatusCodes.Status200OK);

        group.MapGet("/live-stream", async (
                string title,
                string? currency,
                string? eventType,
                ICalendarLiveStreamResolver resolver,
                CancellationToken cancellationToken) =>
            {
                if (string.IsNullOrWhiteSpace(title))
                {
                    return Results.BadRequest(new { error = "title is required" });
                }

                var stream = await resolver.ResolveAsync(title, currency, eventType, cancellationToken);
                return stream is null
                    ? Results.Ok(new { data = (object?)null })
                    : Results.Ok(new { data = stream });
            })
            .WithName("ResolveCalendarLiveStream")
            .WithOpenApi()
            .Produces(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status400BadRequest);

        return group;
    }
}
