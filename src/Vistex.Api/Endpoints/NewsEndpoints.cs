using Vistex.Application.News.Interfaces;

namespace Vistex.Api.Endpoints;

public static class NewsEndpoints
{
    public static RouteGroupBuilder MapNewsEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/v1/news")
            .WithTags("News");

        group.MapGet("/", async (
                INewsService newsService,
                int? take,
                string? symbol,
                string? category,
                string? importance,
                string? sentiment,
                CancellationToken cancellationToken) =>
            {
                var articles = await newsService.GetLatestAsync(
                    take ?? 50,
                    symbol,
                    category,
                    importance,
                    sentiment,
                    cancellationToken);
                return Results.Ok(new { data = articles });
            })
            .WithName("GetLatestNews")
            .WithOpenApi()
            .Produces(StatusCodes.Status200OK);

        group.MapGet("/headlines", async (
                INewsService newsService,
                int? take,
                CancellationToken cancellationToken) =>
            {
                var articles = await newsService.GetHeadlinesAsync(take ?? 5, cancellationToken);
                return Results.Ok(new { data = articles });
            })
            .WithName("GetNewsHeadlines")
            .WithOpenApi()
            .Produces(StatusCodes.Status200OK);

        group.MapGet("/impact", async (
                INewsService newsService,
                int? hours,
                int? take,
                CancellationToken cancellationToken) =>
            {
                var data = await newsService.GetImpactAsync(
                    hours ?? 24,
                    take ?? 10,
                    cancellationToken);
                return Results.Ok(new { data });
            })
            .WithName("GetNewsImpact")
            .WithOpenApi()
            .Produces(StatusCodes.Status200OK);

        group.MapGet("/by-symbols", async (
                INewsService newsService,
                string? symbols,
                int? take,
                CancellationToken cancellationToken) =>
            {
                var list = (symbols ?? string.Empty)
                    .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                var articles = await newsService.GetBySymbolsAsync(
                    list,
                    take ?? 20,
                    cancellationToken);
                return Results.Ok(new { data = articles });
            })
            .WithName("GetNewsBySymbols")
            .WithOpenApi()
            .Produces(StatusCodes.Status200OK);

        group.MapGet("/providers/health", async (
                INewsService newsService,
                CancellationToken cancellationToken) =>
            {
                var data = await newsService.GetProviderHealthAsync(cancellationToken);
                return Results.Ok(new { data });
            })
            .WithName("GetNewsProviderHealth")
            .WithOpenApi()
            .Produces(StatusCodes.Status200OK);

        group.MapGet("/{id:guid}", async (
                Guid id,
                INewsService newsService,
                CancellationToken cancellationToken) =>
            {
                var article = await newsService.GetByIdAsync(id, cancellationToken);
                return article is null ? Results.NotFound() : Results.Ok(new { data = article });
            })
            .WithName("GetNewsById")
            .WithOpenApi()
            .Produces(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status404NotFound);

        group.MapPost("/ingest", async (
                IHostEnvironment environment,
                INewsIngestionService ingestionService,
                CancellationToken cancellationToken) =>
            {
                // NewsRefreshWorker handles ingest on a schedule. Manual trigger is
                // Development-only so a public compose stack cannot be spam-scraped.
                if (!environment.IsDevelopment())
                {
                    return Results.NotFound();
                }

                var result = await ingestionService.IngestAsync(cancellationToken);
                return Results.Ok(new
                {
                    articlesPersisted = result.ArticlesPersisted,
                    duplicatesDetected = result.DuplicatesDetected,
                    providerErrors = result.ProviderErrors
                });
            })
            .WithName("IngestNews")
            .WithOpenApi()
            .Produces(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status404NotFound);

        return group;
    }
}
