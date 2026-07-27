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

        return group;
    }
}
