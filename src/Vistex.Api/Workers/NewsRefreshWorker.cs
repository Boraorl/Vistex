using Microsoft.Extensions.Options;
using Vistex.Application.News.Interfaces;
using Vistex.Application.News.Options;

namespace Vistex.Api.Workers;

public sealed class NewsRefreshWorker(
    IServiceScopeFactory scopeFactory,
    IOptions<NewsOptions> options,
    ILogger<NewsRefreshWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await RunIngestionCycleAsync(stoppingToken);

        var intervalSeconds = Math.Max(30, options.Value.IngestionIntervalSeconds);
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
                "News refresh persisted {Count} articles ({Duplicates} duplicates linked)",
                result.ArticlesPersisted,
                result.DuplicatesDetected);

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
            logger.LogError(ex, "News refresh cycle failed");
        }
    }
}
