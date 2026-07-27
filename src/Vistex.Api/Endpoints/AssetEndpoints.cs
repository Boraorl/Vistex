using Vistex.Application.Market.Interfaces;

namespace Vistex.Api.Endpoints;

public static class AssetEndpoints
{
    public static RouteGroupBuilder MapAssetEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/v1/assets")
            .WithTags("Assets");

        group.MapGet("/{symbol}/intelligence", async (
                string symbol,
                IAssetIntelligenceService intelligence,
                CancellationToken cancellationToken) =>
            {
                var data = await intelligence.GetAsync(symbol, cancellationToken);
                if (data is null)
                {
                    return Results.NotFound(new { message = $"No asset intelligence for '{symbol}'." });
                }

                return Results.Ok(new { data });
            })
            .WithName("GetAssetIntelligence")
            .WithOpenApi()
            .Produces(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status404NotFound);

        return group;
    }
}
