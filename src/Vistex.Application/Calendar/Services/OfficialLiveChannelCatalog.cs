using Vistex.Application.Calendar.Dtos;

namespace Vistex.Application.Calendar.Services;

/// <summary>
/// Maps broadcast-eligible speech/press events to official central-bank YouTube channels.
/// </summary>
public static class OfficialLiveChannelCatalog
{
    public static readonly (string ChannelId, string SourceName, string Label) Fed =
        ("UCAzhpt9DmG6PnHXjmJTvRGQ", "Federal Reserve", "Watch Fed");

    public static readonly (string ChannelId, string SourceName, string Label) Ecb =
        ("UCRYnntr30z3ZPepq2-TuSQA", "European Central Bank", "Watch ECB");

    public static readonly (string ChannelId, string SourceName, string Label) Boe =
        ("UCY70MMJ8Rj4wtwt7bVN6hIA", "Bank of England", "Watch BoE");

    public static LiveStreamDto? TryResolve(string title, string? currency, string? eventType)
    {
        if (!BroadcastEligibility.IsEligible(title, eventType))
        {
            return null;
        }

        var lower = title.Trim().ToLowerInvariant();
        var ccy = (currency ?? string.Empty).Trim().ToUpperInvariant();

        if (ccy == "USD"
            || lower.Contains("fed", StringComparison.Ordinal)
            || lower.Contains("fomc", StringComparison.Ordinal)
            || lower.Contains("powell", StringComparison.Ordinal)
            || lower.Contains("federal reserve", StringComparison.Ordinal))
        {
            return FromChannel(Fed);
        }

        if (ccy == "EUR"
            || lower.Contains("ecb", StringComparison.Ordinal)
            || lower.Contains("lagarde", StringComparison.Ordinal)
            || lower.Contains("european central", StringComparison.Ordinal))
        {
            return FromChannel(Ecb);
        }

        if (ccy == "GBP"
            || lower.Contains("boe", StringComparison.Ordinal)
            || lower.Contains("bank of england", StringComparison.Ordinal)
            || lower.Contains("bailey", StringComparison.Ordinal))
        {
            return FromChannel(Boe);
        }

        return null;
    }

    private static LiveStreamDto FromChannel((string ChannelId, string SourceName, string Label) channel)
        => new(
            "channel",
            $"https://www.youtube.com/embed/live_stream?channel={channel.ChannelId}&autoplay=1",
            channel.SourceName,
            $"https://www.youtube.com/channel/{channel.ChannelId}/live",
            null,
            channel.ChannelId,
            null,
            IsLiveNow: null,
            ScheduledStart: null,
            ResolvedAt: DateTimeOffset.UtcNow);
}
