using Vistex.Application.Market.Interfaces;

namespace Vistex.Api.Endpoints;

public static class MarketEndpoints
{
    public static RouteGroupBuilder MapMarketEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/v1/market")
            .WithTags("Market");

        group.MapGet("/quotes", async (IQuoteService quoteService, CancellationToken cancellationToken) =>
            {
                var quotes = await quoteService.GetLatestQuotesAsync(cancellationToken);
                return Results.Ok(new { data = quotes });
            })
            .WithName("GetMarketQuotes")
            .WithOpenApi()
            .Produces(StatusCodes.Status200OK);

        group.MapGet("/quotes/{symbol}/chart", async (
                HttpContext httpContext,
                string symbol,
                int? days,
                IChartService chartService,
                CancellationToken cancellationToken) =>
            {
                var allowedDays = new[] { 1, 7, 30, 90, 365 };
                var resolvedDays = allowedDays.Contains(days ?? 7) ? days ?? 7 : 7;

                var chart = await chartService.GetChartAsync(symbol, resolvedDays, cancellationToken);
                if (chart is null)
                {
                    return Results.NotFound(new
                    {
                        message = $"Chart data isn't available for '{symbol}' yet."
                    });
                }

                httpContext.Response.Headers.CacheControl = "no-store, no-cache";
                return Results.Ok(new { data = chart });
            })
            .WithName("GetAssetChart")
            .WithOpenApi()
            .Produces(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status404NotFound);

        group.MapGet("/quotes/{symbol}/profile", async (
                string symbol,
                IAssetProfileProvider profileProvider,
                CancellationToken cancellationToken) =>
            {
                var profile = await profileProvider.GetProfileAsync(symbol, cancellationToken);
                if (profile is null)
                {
                    return Results.NotFound(new
                    {
                        message = $"No fundamentals profile available for '{symbol}'."
                    });
                }

                return Results.Ok(new { data = profile });
            })
            .WithName("GetAssetProfile")
            .WithOpenApi()
            .Produces(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status404NotFound);

        group.MapPost("/ingest", async (
                IHostEnvironment environment,
                IMarketDataIngestionService ingestionService,
                CancellationToken cancellationToken) =>
            {
                // Workers already refresh quotes. Public ingest burns provider credits —
                // keep the manual trigger for local Development only.
                if (!environment.IsDevelopment())
                {
                    return Results.NotFound();
                }

                var result = await ingestionService.IngestAsync(cancellationToken);
                return Results.Ok(new
                {
                    quotesPersisted = result.QuotesPersisted,
                    providerErrors = result.ProviderErrors
                });
            })
            .WithName("IngestMarketData")
            .WithOpenApi()
            .Produces(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status404NotFound);

        return group;
    }
}
