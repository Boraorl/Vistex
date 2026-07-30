using Vistex.Application.Calendar.Services;

namespace Vistex.UnitTests.Calendar;

public sealed class BroadcastEligibilityTests
{
    [Theory]
    [InlineData("BOE Gov Bailey Speaks", "Rates", true)]
    [InlineData("FOMC Press Conference", "Speech", true)]
    [InlineData("Fed Chair Powell Speaks", "Speech", true)]
    [InlineData("BOE Monetary Policy Report", "Speech", false)]
    [InlineData("Monetary Policy Summary", "Unknown", false)]
    [InlineData("Official Bank Rate", "Rates", false)]
    [InlineData("MPC Official Bank Rate Votes", "Rates", false)]
    [InlineData("Core CPI m/m", "Cpi", false)]
    [InlineData("ECB Press Conference", "Speech", true)]
    public void IsEligible_MatchesExpectations(string title, string eventType, bool expected)
    {
        Assert.Equal(expected, BroadcastEligibility.IsEligible(title, eventType));
    }
}

public sealed class BroadcastWindowTests
{
    private static readonly DateTimeOffset When = new(2026, 7, 30, 14, 0, 0, TimeSpan.FromHours(3));

    [Fact]
    public void OnAir_WhenProbeSaysLive_EvenPastSoftClose()
    {
        var now = When + TimeSpan.FromHours(4);
        var state = BroadcastWindow.Evaluate(When, now, isLiveNow: true, lastOnAirAt: null);
        Assert.Equal(BroadcastWindow.BroadcastState.OnAir, state);
    }

    [Fact]
    public void Available_InsideSoftWindow()
    {
        var now = When - TimeSpan.FromMinutes(55);
        var state = BroadcastWindow.Evaluate(When, now, isLiveNow: false, lastOnAirAt: null);
        Assert.Equal(BroadcastWindow.BroadcastState.Available, state);
    }

    [Fact]
    public void None_BeforeSoftOpen()
    {
        var now = When - TimeSpan.FromHours(2);
        var state = BroadcastWindow.Evaluate(When, now, isLiveNow: false, lastOnAirAt: null);
        Assert.Equal(BroadcastWindow.BroadcastState.None, state);
    }

    [Fact]
    public void Available_DuringGraceAfterLastOnAir()
    {
        var now = When + TimeSpan.FromHours(4);
        var lastOnAir = now - TimeSpan.FromMinutes(5);
        var state = BroadcastWindow.Evaluate(When, now, isLiveNow: false, lastOnAirAt: lastOnAir);
        Assert.Equal(BroadcastWindow.BroadcastState.Available, state);
    }

    [Fact]
    public void None_PastHardMaxWhenNotLive()
    {
        var now = When + TimeSpan.FromHours(7);
        var state = BroadcastWindow.Evaluate(When, now, isLiveNow: false, lastOnAirAt: now - TimeSpan.FromMinutes(1));
        Assert.Equal(BroadcastWindow.BroadcastState.None, state);
    }

    [Fact]
    public void None_WhenConfirmedNotLivePastPostEndGrace()
    {
        var now = When + TimeSpan.FromMinutes(90);
        var state = BroadcastWindow.Evaluate(
            When,
            now,
            isLiveNow: false,
            lastOnAirAt: null,
            confirmedNotLive: true);
        Assert.Equal(BroadcastWindow.BroadcastState.None, state);
    }

    [Fact]
    public void Available_WhenConfirmedNotLiveWithinPostEndGrace()
    {
        var now = When + TimeSpan.FromMinutes(10);
        var state = BroadcastWindow.Evaluate(
            When,
            now,
            isLiveNow: false,
            lastOnAirAt: null,
            confirmedNotLive: true);
        Assert.Equal(BroadcastWindow.BroadcastState.Available, state);
    }

    [Fact]
    public void Available_WhenConfirmedNotLiveButUpcomingSchedule()
    {
        var now = When + TimeSpan.FromHours(1);
        var scheduled = now + TimeSpan.FromMinutes(30);
        var state = BroadcastWindow.Evaluate(
            When,
            now,
            isLiveNow: false,
            lastOnAirAt: null,
            confirmedNotLive: true,
            scheduledStart: scheduled);
        Assert.Equal(BroadcastWindow.BroadcastState.Available, state);
    }

    [Fact]
    public void JustReleased_WithinFifteenMinutes()
    {
        Assert.True(BroadcastWindow.IsJustReleased(When, When + TimeSpan.FromMinutes(6)));
        Assert.False(BroadcastWindow.IsJustReleased(When, When + TimeSpan.FromMinutes(20)));
        Assert.False(BroadcastWindow.IsJustReleased(When, When - TimeSpan.FromMinutes(1)));
    }
}
