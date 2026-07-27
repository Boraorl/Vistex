using Vistex.Domain.Common;

namespace Vistex.Domain.News;

/// <summary>
/// Per-RSS-feed health snapshot for ops / demo dashboards.
/// </summary>
public sealed class NewsProviderHealth : Entity
{
    public string ProviderName { get; private set; } = string.Empty;
    public string Status { get; private set; } = NewsProviderStatuses.Unknown;
    public DateTimeOffset? LastSuccessAt { get; private set; }
    public DateTimeOffset? LastFailureAt { get; private set; }
    public string? LastError { get; private set; }
    public int LastItemCount { get; private set; }
    public int LastLatencyMs { get; private set; }
    public int ConsecutiveFailures { get; private set; }

    private NewsProviderHealth()
    {
    }

    public static NewsProviderHealth Create(string providerName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(providerName);
        return new NewsProviderHealth
        {
            ProviderName = providerName.Trim()
        };
    }

    public void RecordSuccess(int itemCount, int latencyMs)
    {
        LastSuccessAt = DateTimeOffset.UtcNow;
        LastItemCount = Math.Max(0, itemCount);
        LastLatencyMs = Math.Max(0, latencyMs);
        LastError = null;
        ConsecutiveFailures = 0;
        Status = NewsProviderStatuses.Ok;
        Touch();
    }

    public void RecordFailure(string error, int latencyMs)
    {
        LastFailureAt = DateTimeOffset.UtcNow;
        LastError = string.IsNullOrWhiteSpace(error) ? "unknown" : error.Trim()[..Math.Min(error.Trim().Length, 512)];
        LastLatencyMs = Math.Max(0, latencyMs);
        ConsecutiveFailures += 1;
        Status = ConsecutiveFailures >= 3 ? NewsProviderStatuses.Down : NewsProviderStatuses.Degraded;
        Touch();
    }
}

public static class NewsProviderStatuses
{
    public const string Ok = "Ok";
    public const string Degraded = "Degraded";
    public const string Down = "Down";
    public const string Unknown = "Unknown";
}
