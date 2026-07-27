using Vistex.Application.News.Interfaces;
using Microsoft.Extensions.Options;
using Vistex.Application.News.Options;

namespace Vistex.Worker.Workers;

public sealed class NewsIngestionWorker(
    IServiceScopeFactory scopeFactory,
    IOptions<NewsOptions> options,
    ILogger<NewsIngestionWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        logger.LogInformation("News ingestion worker started");

        await RunIngestionCycleAsync(stoppingToken);

        var intervalSeconds = Math.Max(60, options.Value.IngestionIntervalSeconds);
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(intervalSeconds));

        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            await RunIngestionCycleAsync(stoppingToken);
        }
    }

    private async Task RunIngestionCycleAsync(CancellationToken stoppingToken)
    {
        try
        {
            using var scope = scopeFactory.CreateScope();
            var ingestion = scope.ServiceProvider.GetRequiredService<INewsIngestionService>();
            var result = await ingestion.IngestAsync(stoppingToken);

            logger.LogInformation(
                "News ingestion persisted {Count} articles ({Duplicates} duplicates linked). Provider errors: {ErrorCount}",
                result.ArticlesPersisted,
                result.DuplicatesDetected,
                result.ProviderErrors.Count);

            foreach (var error in result.ProviderErrors)
            {
                logger.LogWarning("News provider error: {Error}", error);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "News ingestion cycle failed");
        }
    }
}
