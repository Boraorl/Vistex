using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Vistex.Application.Calendar.Dtos;
using Vistex.Application.Calendar.Interfaces;
using Vistex.Application.Calendar.Services;
using Vistex.Infrastructure.Options;

namespace Vistex.Infrastructure.Calendar;

/// <summary>
/// Resolves a watchable stream for broadcast-eligible calendar rows
/// (official channel, then YouTube live search), then probes whether it is on air.
/// </summary>
public sealed partial class CalendarLiveStreamResolver(
    HttpClient httpClient,
    IMemoryCache cache,
    IOptions<YouTubeOptions> youTubeOptions,
    ILogger<CalendarLiveStreamResolver> logger) : ICalendarLiveStreamResolver
{
    private sealed record ResolvedTarget(
        string Kind,
        string EmbedUrl,
        string SourceName,
        string? SourceUrl,
        string? VideoId,
        string? ChannelId,
        string? VideoTitle);

    public async Task<LiveStreamDto?> ResolveAsync(
        string title,
        string? currency,
        string? eventType,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(title))
        {
            return null;
        }

        if (!BroadcastEligibility.IsEligible(title, eventType))
        {
            return null;
        }

        var official = OfficialLiveChannelCatalog.TryResolve(title, currency, eventType);
        ResolvedTarget? target = official is null
            ? null
            : new ResolvedTarget(
                official.Kind,
                official.EmbedUrl,
                official.SourceName,
                official.SourceUrl,
                official.VideoId,
                official.ChannelId,
                official.VideoTitle);

        var opts = youTubeOptions.Value;
        var cacheTtl = TimeSpan.FromMinutes(Math.Clamp(opts.CacheMinutes, 5, 15));
        var query = BuildSearchQuery(title, currency);
        var cacheKey = $"calendar-live-stream-target:{query}";

        if (target is null && cache.TryGetValue(cacheKey, out ResolvedTarget? cached) && cached is not null)
        {
            target = cached;
        }

        if (target is null)
        {
            LiveStreamDto? found = null;
            var apiKey = opts.ApiKey;
            if (!string.IsNullOrWhiteSpace(apiKey) && TryConsumeApiSearchSlot(opts.MaxApiSearchesPerDay))
            {
                found = await SearchViaDataApiAsync(query, apiKey, cancellationToken);
            }
            else if (!string.IsNullOrWhiteSpace(apiKey))
            {
                logger.LogInformation(
                    "YouTube Data API daily search cap reached ({Max}/day UTC); using HTML lookup",
                    Math.Max(1, opts.MaxApiSearchesPerDay));
            }

            found ??= await SearchViaHtmlAsync(query, cancellationToken);
            if (found is not null)
            {
                target = new ResolvedTarget(
                    found.Kind,
                    found.EmbedUrl,
                    found.SourceName,
                    found.SourceUrl,
                    found.VideoId,
                    found.ChannelId,
                    found.VideoTitle);
                cache.Set(cacheKey, target, cacheTtl);
            }
        }

        if (target is null)
        {
            return null;
        }

        // Prefer a concrete live video when we only have a channel.
        if (string.IsNullOrWhiteSpace(target.VideoId) && !string.IsNullOrWhiteSpace(target.ChannelId))
        {
            var liveVideo = await TryResolveChannelLiveVideoAsync(
                target.ChannelId,
                opts.ApiKey,
                cancellationToken);
            if (liveVideo is not null)
            {
                target = liveVideo;
            }
        }

        var (isLiveNow, scheduledStart) = await ProbeAsync(target, opts.ApiKey, cancellationToken);

        // Channel embed without a concrete video means there is no active/upcoming
        // stream to embed — claim not-live so the UI does not stick on "Awaiting"
        // or iframe YouTube's empty live_stream URL ("video unavailable").
        if (string.IsNullOrWhiteSpace(target.VideoId) && isLiveNow is null)
        {
            isLiveNow = false;
        }

        return ToDto(target, isLiveNow, scheduledStart);
    }

    private bool TryConsumeApiSearchSlot(int maxPerDay)
    {
        var cap = Math.Clamp(maxPerDay, 1, 100);
        var dayKey = $"youtube-api-searches:{DateTime.UtcNow:yyyy-MM-dd}";
        var count = cache.GetOrCreate(dayKey, e =>
        {
            e.AbsoluteExpiration = DateTimeOffset.UtcNow.Date.AddDays(1);
            return 0;
        });

        if (count >= cap)
        {
            return false;
        }

        cache.Set(dayKey, count + 1, new MemoryCacheEntryOptions
        {
            AbsoluteExpiration = DateTimeOffset.UtcNow.Date.AddDays(1)
        });
        return true;
    }

    private static string BuildSearchQuery(string title, string? currency)
    {
        var ccy = string.IsNullOrWhiteSpace(currency) ? string.Empty : currency.Trim().ToUpperInvariant();
        return string.IsNullOrEmpty(ccy) ? $"{title.Trim()} live" : $"{ccy} {title.Trim()} live";
    }

    private async Task<LiveStreamDto?> SearchViaDataApiAsync(
        string query,
        string apiKey,
        CancellationToken cancellationToken)
    {
        try
        {
            var path =
                "youtube/v3/search?part=snippet&type=video&eventType=live&maxResults=1"
                + $"&q={Uri.EscapeDataString(query)}"
                + $"&key={Uri.EscapeDataString(apiKey)}";

            using var response = await httpClient.GetAsync(
                new Uri(new Uri("https://www.googleapis.com/"), path),
                cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning(
                    "YouTube Data API live search failed with {Status}",
                    (int)response.StatusCode);
                return null;
            }

            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
            using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
            if (!doc.RootElement.TryGetProperty("items", out var items)
                || items.ValueKind != JsonValueKind.Array
                || items.GetArrayLength() == 0)
            {
                return null;
            }

            var item = items[0];
            var videoId = item.GetProperty("id").GetProperty("videoId").GetString();
            if (string.IsNullOrWhiteSpace(videoId))
            {
                return null;
            }

            var snippet = item.GetProperty("snippet");
            var videoTitle = snippet.TryGetProperty("title", out var t) ? t.GetString() : null;
            var channelTitle = snippet.TryGetProperty("channelTitle", out var c)
                ? c.GetString()
                : "YouTube Live";

            return FromVideo(videoId, channelTitle ?? "YouTube Live", videoTitle);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "YouTube Data API live search threw");
            return null;
        }
    }

    private async Task<LiveStreamDto?> SearchViaHtmlAsync(
        string query,
        CancellationToken cancellationToken)
    {
        try
        {
            // sp=EgJAAQ%253D%253D → Live filter on YouTube search.
            var url =
                "https://www.youtube.com/results?search_query="
                + Uri.EscapeDataString(query)
                + "&sp=EgJAAQ%253D%253D";

            using var request = new HttpRequestMessage(HttpMethod.Get, url);
            request.Headers.TryAddWithoutValidation(
                "Accept-Language",
                "en-US,en;q=0.9");

            using var response = await httpClient.SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                return null;
            }

            var html = await response.Content.ReadAsStringAsync(cancellationToken);
            var videoId = ExtractFirstLiveVideoId(html);
            if (string.IsNullOrWhiteSpace(videoId))
            {
                return null;
            }

            return FromVideo(videoId, "YouTube Live", null);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "YouTube HTML live search failed for {Query}", query);
            return null;
        }
    }

    private async Task<ResolvedTarget?> TryResolveChannelLiveVideoAsync(
        string channelId,
        string? apiKey,
        CancellationToken cancellationToken)
    {
        if (!string.IsNullOrWhiteSpace(apiKey) && TryConsumeApiSearchSlot(youTubeOptions.Value.MaxApiSearchesPerDay))
        {
            try
            {
                var path =
                    "youtube/v3/search?part=snippet&type=video&eventType=live&maxResults=1"
                    + $"&channelId={Uri.EscapeDataString(channelId)}"
                    + $"&key={Uri.EscapeDataString(apiKey)}";

                using var response = await httpClient.GetAsync(
                    new Uri(new Uri("https://www.googleapis.com/"), path),
                    cancellationToken);

                if (response.IsSuccessStatusCode)
                {
                    await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
                    using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
                    if (doc.RootElement.TryGetProperty("items", out var items)
                        && items.ValueKind == JsonValueKind.Array
                        && items.GetArrayLength() > 0)
                    {
                        var videoId = items[0].GetProperty("id").GetProperty("videoId").GetString();
                        var snippet = items[0].GetProperty("snippet");
                        var videoTitle = snippet.TryGetProperty("title", out var t) ? t.GetString() : null;
                        var channelTitle = snippet.TryGetProperty("channelTitle", out var c)
                            ? c.GetString()
                            : "YouTube Live";
                        if (!string.IsNullOrWhiteSpace(videoId))
                        {
                            var dto = FromVideo(videoId, channelTitle ?? "YouTube Live", videoTitle);
                            return new ResolvedTarget(
                                dto.Kind,
                                dto.EmbedUrl,
                                dto.SourceName,
                                dto.SourceUrl,
                                dto.VideoId,
                                channelId,
                                dto.VideoTitle);
                        }
                    }
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogWarning(ex, "Channel live search failed for {ChannelId}", channelId);
            }
        }

        try
        {
            var url = $"https://www.youtube.com/channel/{channelId}/live";
            using var request = new HttpRequestMessage(HttpMethod.Get, url);
            request.Headers.TryAddWithoutValidation("Accept-Language", "en-US,en;q=0.9");
            using var response = await httpClient.SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                return null;
            }

            var html = await response.Content.ReadAsStringAsync(cancellationToken);
            var videoId = ExtractVideoIdFromWatchUrl(html) ?? ExtractFirstLiveVideoId(html);
            if (string.IsNullOrWhiteSpace(videoId))
            {
                return null;
            }

            var dto = FromVideo(videoId, "YouTube Live", null);
            return new ResolvedTarget(
                dto.Kind,
                dto.EmbedUrl,
                dto.SourceName,
                dto.SourceUrl,
                dto.VideoId,
                channelId,
                dto.VideoTitle);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Channel /live HTML lookup failed for {ChannelId}", channelId);
            return null;
        }
    }

    private async Task<(bool? IsLiveNow, DateTimeOffset? ScheduledStart)> ProbeAsync(
        ResolvedTarget target,
        string? apiKey,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(target.VideoId))
        {
            // Channel embed without a concrete video — do not claim on-air.
            return (null, null);
        }

        if (!string.IsNullOrWhiteSpace(apiKey))
        {
            try
            {
                var path =
                    "youtube/v3/videos?part=liveStreamingDetails,snippet"
                    + $"&id={Uri.EscapeDataString(target.VideoId)}"
                    + $"&key={Uri.EscapeDataString(apiKey)}";

                using var response = await httpClient.GetAsync(
                    new Uri(new Uri("https://www.googleapis.com/"), path),
                    cancellationToken);

                if (response.IsSuccessStatusCode)
                {
                    await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
                    using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
                    if (doc.RootElement.TryGetProperty("items", out var items)
                        && items.ValueKind == JsonValueKind.Array
                        && items.GetArrayLength() > 0)
                    {
                        var item = items[0];
                        DateTimeOffset? scheduled = null;
                        bool? isLive = null;

                        if (item.TryGetProperty("liveStreamingDetails", out var live)
                            && live.ValueKind == JsonValueKind.Object)
                        {
                            if (live.TryGetProperty("scheduledStartTime", out var sched)
                                && DateTimeOffset.TryParse(sched.GetString(), out var schedDt))
                            {
                                scheduled = schedDt;
                            }

                            var hasStart = live.TryGetProperty("actualStartTime", out var start)
                                && !string.IsNullOrWhiteSpace(start.GetString());
                            var hasEnd = live.TryGetProperty("actualEndTime", out var end)
                                && !string.IsNullOrWhiteSpace(end.GetString());
                            isLive = hasStart && !hasEnd;
                        }

                        return (isLive, scheduled);
                    }
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogWarning(ex, "YouTube videos probe failed for {VideoId}", target.VideoId);
            }
        }

        // HTML fallback: watch page LIVE badge.
        try
        {
            var url = $"https://www.youtube.com/watch?v={target.VideoId}";
            using var request = new HttpRequestMessage(HttpMethod.Get, url);
            request.Headers.TryAddWithoutValidation("Accept-Language", "en-US,en;q=0.9");
            using var response = await httpClient.SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                return (null, null);
            }

            var html = await response.Content.ReadAsStringAsync(cancellationToken);
            return ParseHtmlLiveProbe(html);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "HTML live probe failed for {VideoId}", target.VideoId);
            return (null, null);
        }
    }

    /// <summary>
    /// Parses YouTube watch-page HTML for live state. Prefer explicit
    /// <c>isLiveNow</c> / <c>isUpcoming</c>; never treat generic <c>isLive</c>
    /// (false-positive on upcoming waiting rooms).
    /// </summary>
    public static (bool? IsLiveNow, DateTimeOffset? ScheduledStart) ParseHtmlLiveProbe(string html)
    {
        if (string.IsNullOrEmpty(html))
        {
            return (null, null);
        }

        var scheduled = ExtractScheduledStart(html);

        // Upcoming waiting room — check before any loose "live" signals.
        if (html.Contains("\"isUpcoming\":true", StringComparison.Ordinal)
            || html.Contains("isUpcoming\":true", StringComparison.Ordinal))
        {
            return (false, scheduled);
        }

        if (html.Contains("\"isLiveNow\":true", StringComparison.Ordinal)
            || html.Contains("isLiveNow\":true", StringComparison.Ordinal))
        {
            return (true, scheduled);
        }

        if (html.Contains("\"isLiveNow\":false", StringComparison.Ordinal)
            || html.Contains("isLiveNow\":false", StringComparison.Ordinal))
        {
            return (false, scheduled);
        }

        // LIVE_NOW badge is reliable for search cards / some watch shells.
        if (html.Contains("BADGE_STYLE_TYPE_LIVE_NOW", StringComparison.Ordinal)
            && !html.Contains("BADGE_STYLE_TYPE_UPCOMING", StringComparison.Ordinal))
        {
            return (true, scheduled);
        }

        return (null, scheduled);
    }

    public static DateTimeOffset? ExtractScheduledStart(string html)
    {
        if (string.IsNullOrEmpty(html))
        {
            return null;
        }

        var iso = StartTimestampRegex().Match(html);
        if (iso.Success && DateTimeOffset.TryParse(iso.Groups[1].Value, out var fromIso))
        {
            return fromIso;
        }

        var unix = ScheduledStartUnixRegex().Match(html);
        if (unix.Success && long.TryParse(unix.Groups[1].Value, out var seconds))
        {
            // YouTube sometimes embeds seconds, sometimes ms.
            var ms = seconds > 10_000_000_000L ? seconds : seconds * 1000L;
            return DateTimeOffset.FromUnixTimeMilliseconds(ms);
        }

        return null;
    }

    public static string? ExtractFirstLiveVideoId(string html)
    {
        if (string.IsNullOrEmpty(html))
        {
            return null;
        }

        var nearLive = NearLiveVideoIdRegex().Match(html);
        if (!nearLive.Success)
        {
            return null;
        }

        if (nearLive.Groups[1].Success && nearLive.Groups[1].Length > 0)
        {
            return nearLive.Groups[1].Value;
        }

        return nearLive.Groups[2].Success ? nearLive.Groups[2].Value : null;
    }

    public static string? ExtractVideoIdFromWatchUrl(string html)
    {
        if (string.IsNullOrEmpty(html))
        {
            return null;
        }

        var match = WatchVideoIdRegex().Match(html);
        if (!match.Success)
        {
            return null;
        }

        for (var i = 1; i < match.Groups.Count; i++)
        {
            if (match.Groups[i].Success && match.Groups[i].Length > 0)
            {
                return match.Groups[i].Value;
            }
        }

        return null;
    }

    private static LiveStreamDto FromVideo(string videoId, string sourceName, string? videoTitle)
        => new(
            "video",
            $"https://www.youtube.com/embed/{videoId}?autoplay=1",
            sourceName,
            $"https://www.youtube.com/watch?v={videoId}",
            videoId,
            null,
            videoTitle,
            IsLiveNow: null,
            ScheduledStart: null,
            ResolvedAt: DateTimeOffset.UtcNow);

    private static LiveStreamDto ToDto(
        ResolvedTarget target,
        bool? isLiveNow,
        DateTimeOffset? scheduledStart)
        => new(
            target.Kind,
            target.EmbedUrl,
            target.SourceName,
            target.SourceUrl,
            target.VideoId,
            target.ChannelId,
            target.VideoTitle,
            isLiveNow,
            scheduledStart,
            DateTimeOffset.UtcNow);

    [GeneratedRegex(
        "\"badgeStyle\":\"BADGE_STYLE_TYPE_LIVE_NOW\".{0,1200}?\"videoId\":\"([\\w-]{11})\"|\"videoId\":\"([\\w-]{11})\".{0,1200}?\"badgeStyle\":\"BADGE_STYLE_TYPE_LIVE_NOW\"",
        RegexOptions.Singleline)]
    private static partial Regex NearLiveVideoIdRegex();

    [GeneratedRegex(
        "\"videoDetails\":\\{[^\\}]*\"videoId\":\"([\\w-]{11})\"|"
        + "\"canonicalBaseUrl\":\"/watch\\?v=([\\w-]{11})\"|"
        + "og:url\" content=\"https://www\\.youtube\\.com/watch\\?v=([\\w-]{11})",
        RegexOptions.Singleline)]
    private static partial Regex WatchVideoIdRegex();

    [GeneratedRegex("\"startTimestamp\":\"([^\"]+)\"")]
    private static partial Regex StartTimestampRegex();

    [GeneratedRegex("\"scheduledStartTime\":\"(\\d+)\"")]
    private static partial Regex ScheduledStartUnixRegex();
}
