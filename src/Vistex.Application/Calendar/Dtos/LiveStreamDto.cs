namespace Vistex.Application.Calendar.Dtos;

public sealed record LiveStreamDto(
    string Kind,
    string EmbedUrl,
    string SourceName,
    string? SourceUrl,
    string? VideoId,
    string? ChannelId,
    string? VideoTitle,
    bool? IsLiveNow,
    DateTimeOffset? ScheduledStart,
    DateTimeOffset ResolvedAt);
