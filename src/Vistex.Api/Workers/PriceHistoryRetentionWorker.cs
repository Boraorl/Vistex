using Vistex.Application.Market.Interfaces;

namespace Vistex.Api.Workers;

/// <summary>
/// Keeps the 1-minute price history table bounded: deletes buckets older than
/// <see cref="RetentionPeriod"/>. Runs once shortly after startup (in case the
/// process was down for a while) and then daily.
/// </summary>
public sealed class PriceHistoryRetentionWorker(
    IServiceScopeFactory scopeFactory,
    ILogger<PriceHistoryRetentionWorker> logger) : BackgroundService
{
    private static readonly TimeSpan RetentionPeriod = TimeSpan.FromDays(90);
    private static readonly TimeSpan RunInterval = TimeSpan.FromHours(24);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await RunOnceAsync(stoppingToken);

        using var timer = new PeriodicTimer(RunInterval);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            await RunOnceAsync(stoppingToken);
        }
    }

    private async Task RunOnceAsync(CancellationToken stoppingToken)
    {
        try
        {
            using var scope = scopeFactory.CreateScope();
            var store = scope.ServiceProvider.GetRequiredService<IPriceHistoryStore>();

            var cutoff = DateTimeOffset.UtcNow - RetentionPeriod;
            var deleted = await store.DeleteOlderThanAsync(cutoff, stoppingToken);

            if (deleted > 0)
            {
                logger.LogInformation(
                    "[History] Retention cleanup deleted {Count} historical record(s) older than {Cutoff:yyyy-MM-dd}",
                    deleted,
                    cutoff);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "[History] Retention cleanup failed");
        }
    }
}
