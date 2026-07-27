using Vistex.Application.News.Interfaces;

namespace Vistex.Api.Workers;

public sealed class NewsSymbolEnrichmentWorker(
    IServiceScopeFactory scopeFactory,
    ILogger<NewsSymbolEnrichmentWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Let news ingest settle first.
        await Task.Delay(TimeSpan.FromSeconds(20), stoppingToken);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = scopeFactory.CreateScope();
                var enrichment = scope.ServiceProvider.GetRequiredService<INewsSymbolEnrichmentService>();
                await enrichment.EnrichPendingAsync(80, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "News symbol enrichment cycle failed");
            }

            await Task.Delay(TimeSpan.FromMinutes(2), stoppingToken);
        }
    }
}
