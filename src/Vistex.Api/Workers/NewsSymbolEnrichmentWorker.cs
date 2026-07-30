using Vistex.Application.News.Interfaces;

namespace Vistex.Api.Workers;

public sealed class NewsSymbolEnrichmentWorker(
    IServiceScopeFactory scopeFactory,
    ILogger<NewsSymbolEnrichmentWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Let news ingest settle first.
        await Task.Delay(TimeSpan.FromSeconds(15), stoppingToken);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = scopeFactory.CreateScope();
                var enrichment = scope.ServiceProvider.GetRequiredService<INewsSymbolEnrichmentService>();
                // Larger batches after catalog/extractor fixes so false tags are rewritten quickly.
                await enrichment.EnrichPendingAsync(200, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "News symbol enrichment cycle failed");
            }

            await Task.Delay(TimeSpan.FromSeconds(45), stoppingToken);
        }
    }
}
