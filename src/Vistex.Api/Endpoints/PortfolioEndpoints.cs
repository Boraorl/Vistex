using Vistex.Application.Portfolio.Interfaces;
using Vistex.Application.Portfolio.Services;

namespace Vistex.Api.Endpoints;

public static class PortfolioEndpoints
{
    public static RouteGroupBuilder MapPortfolioEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/v1/portfolio")
            .WithTags("Portfolio");

        group.MapGet("/summary", async (
                string? baseCurrency,
                IPortfolioService portfolioService,
                CancellationToken cancellationToken) =>
            {
                var currency = string.IsNullOrWhiteSpace(baseCurrency)
                    ? "TRY"
                    : baseCurrency.Trim().ToUpperInvariant();

                if (!PortfolioService.SupportedBaseCurrencies.Contains(currency))
                {
                    return Results.BadRequest(new
                    {
                        error =
                            $"Invalid baseCurrency '{baseCurrency}'. Expected one of: " +
                            string.Join(", ", PortfolioService.SupportedBaseCurrencies) + ".",
                    });
                }

                var summary = await portfolioService.GetSummaryAsync(currency, cancellationToken);
                return Results.Ok(new { data = summary });
            })
            .WithName("GetPortfolioSummary")
            .WithOpenApi()
            .Produces(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status400BadRequest);

        group.MapGet("/performance", async (
                string? range,
                string? baseCurrency,
                IPortfolioPerformanceService performanceService,
                CancellationToken cancellationToken) =>
            {
                var resolvedRange = string.IsNullOrWhiteSpace(range) ? "30d" : range.Trim().ToLowerInvariant();
                var supportedRanges = new[] { "1d", "7d", "30d", "all" };
                if (!supportedRanges.Contains(resolvedRange))
                {
                    return Results.BadRequest(new
                    {
                        error = $"Invalid range '{range}'. Expected one of: {string.Join(", ", supportedRanges)}.",
                    });
                }

                var currency = string.IsNullOrWhiteSpace(baseCurrency)
                    ? "TRY"
                    : baseCurrency.Trim().ToUpperInvariant();

                if (!PortfolioService.SupportedBaseCurrencies.Contains(currency))
                {
                    return Results.BadRequest(new
                    {
                        error =
                            $"Invalid baseCurrency '{baseCurrency}'. Expected one of: " +
                            string.Join(", ", PortfolioService.SupportedBaseCurrencies) + ".",
                    });
                }

                var performance = await performanceService.GetPerformanceAsync(
                    resolvedRange, currency, cancellationToken);
                return Results.Ok(new { data = performance });
            })
            .WithName("GetPortfolioPerformance")
            .WithOpenApi()
            .Produces(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status400BadRequest);

        group.MapGet("/related-calendar", async (
                string? baseCurrency,
                IPortfolioBookCalendarService bookCalendar,
                CancellationToken cancellationToken) =>
            {
                var currency = string.IsNullOrWhiteSpace(baseCurrency)
                    ? "TRY"
                    : baseCurrency.Trim().ToUpperInvariant();

                if (!PortfolioService.SupportedBaseCurrencies.Contains(currency))
                {
                    return Results.BadRequest(new
                    {
                        error =
                            $"Invalid baseCurrency '{baseCurrency}'. Expected one of: " +
                            string.Join(", ", PortfolioService.SupportedBaseCurrencies) + ".",
                    });
                }

                var data = await bookCalendar.GetBookRelatedAsync(currency, cancellationToken);
                return Results.Ok(new { data });
            })
            .WithName("GetPortfolioRelatedCalendar")
            .WithOpenApi()
            .Produces(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status400BadRequest);

        group.MapGet("/transactions", async (
                IPortfolioService portfolioService,
                CancellationToken cancellationToken) =>
            {
                var transactions = await portfolioService.GetTransactionsAsync(cancellationToken);
                return Results.Ok(new { data = transactions });
            })
            .WithName("GetPortfolioTransactions")
            .WithOpenApi()
            .Produces(StatusCodes.Status200OK);

        group.MapPost("/transactions", async (
                AddTransactionRequestBody body,
                IPortfolioService portfolioService,
                CancellationToken cancellationToken) =>
            {
                try
                {
                    var request = new AddTransactionRequest(
                        body.Symbol,
                        body.Side,
                        body.Quantity,
                        body.PricePerUnit,
                        body.FeeAmount ?? 0m,
                        body.ExecutedAt ?? DateTimeOffset.UtcNow,
                        body.Note);

                    var created = await portfolioService.AddTransactionAsync(request, cancellationToken);
                    return Results.Ok(new { data = created });
                }
                catch (ArgumentException ex)
                {
                    return Results.BadRequest(new { error = ex.Message });
                }
            })
            .WithName("AddPortfolioTransaction")
            .WithOpenApi()
            .Produces(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status400BadRequest);

        group.MapDelete("/transactions/{id:guid}", async (
                Guid id,
                IPortfolioService portfolioService,
                CancellationToken cancellationToken) =>
            {
                var deleted = await portfolioService.DeleteTransactionAsync(id, cancellationToken);
                return deleted ? Results.NoContent() : Results.NotFound();
            })
            .WithName("DeletePortfolioTransaction")
            .WithOpenApi()
            .Produces(StatusCodes.Status204NoContent)
            .Produces(StatusCodes.Status404NotFound);

        return group;
    }
}

public sealed record AddTransactionRequestBody(
    string Symbol,
    string Side,
    decimal Quantity,
    decimal PricePerUnit,
    decimal? FeeAmount,
    DateTimeOffset? ExecutedAt,
    string? Note);
