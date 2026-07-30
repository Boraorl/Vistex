using Vistex.Application.Calendar.Services;
using Vistex.Infrastructure.Calendar;

namespace Vistex.UnitTests.Calendar;

public sealed class LiveStreamResolverTests
{
    [Fact]
    public void OfficialCatalog_MapsFedSpeech()
    {
        var stream = OfficialLiveChannelCatalog.TryResolve(
            "FOMC Press Conference",
            "USD",
            "Speech");

        Assert.NotNull(stream);
        Assert.Equal("channel", stream.Kind);
        Assert.Contains("UCAzhpt9DmG6PnHXjmJTvRGQ", stream.EmbedUrl, StringComparison.Ordinal);
    }

    [Fact]
    public void OfficialCatalog_IgnoresCpiRelease()
    {
        var stream = OfficialLiveChannelCatalog.TryResolve(
            "Core CPI m/m",
            "USD",
            "Cpi");

        Assert.Null(stream);
    }

    [Fact]
    public void OfficialCatalog_IgnoresMonetaryPolicyReport()
    {
        var stream = OfficialLiveChannelCatalog.TryResolve(
            "BOE Monetary Policy Report",
            "GBP",
            "Speech");

        Assert.Null(stream);
    }

    [Fact]
    public void OfficialCatalog_IgnoresMonetaryPolicySummary()
    {
        var stream = OfficialLiveChannelCatalog.TryResolve(
            "Monetary Policy Summary",
            "GBP",
            "Unknown");

        Assert.Null(stream);
    }

    [Fact]
    public void OfficialCatalog_MapsBaileySpeaks()
    {
        var stream = OfficialLiveChannelCatalog.TryResolve(
            "BOE Gov Bailey Speaks",
            "GBP",
            "Rates");

        Assert.NotNull(stream);
        Assert.Contains("UCY70MMJ8Rj4wtwt7bVN6hIA", stream.EmbedUrl, StringComparison.Ordinal);
    }

    [Fact]
    public void ExtractFirstLiveVideoId_FindsBadgeAdjacentId()
    {
        const string html =
            """{"badgeStyle":"BADGE_STYLE_TYPE_LIVE_NOW","something":true,"videoId":"dQw4w9WgXcQ","title":"x"}""";

        var id = CalendarLiveStreamResolver.ExtractFirstLiveVideoId(html);
        Assert.Equal("dQw4w9WgXcQ", id);
    }

    [Fact]
    public void ExtractFirstLiveVideoId_ReturnsNullWhenNoLive()
    {
        const string html = """{"videoId":"dQw4w9WgXcQ","title":"old vod"}""";
        Assert.Null(CalendarLiveStreamResolver.ExtractFirstLiveVideoId(html));
    }

    [Fact]
    public void ParseHtmlLiveProbe_UpcomingWaitingRoom_NotLive_EvenIfIsLiveJsonPresent()
    {
        const string html =
            """
            {"isLiveNow":false,"isUpcoming":true,"startTimestamp":"2026-07-30T12:00:00+00:00","isLive":true}
            """;

        var (isLive, scheduled) = CalendarLiveStreamResolver.ParseHtmlLiveProbe(html);
        Assert.False(isLive);
        Assert.Equal(
            new DateTimeOffset(2026, 7, 30, 12, 0, 0, TimeSpan.Zero),
            scheduled);
    }

    [Fact]
    public void ParseHtmlLiveProbe_LiveNow_True()
    {
        const string html = """{"isLiveNow":true,"isUpcoming":false}""";
        var (isLive, _) = CalendarLiveStreamResolver.ParseHtmlLiveProbe(html);
        Assert.True(isLive);
    }
}
