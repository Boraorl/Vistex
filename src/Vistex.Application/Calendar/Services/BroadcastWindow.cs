namespace Vistex.Application.Calendar.Services;

/// <summary>
/// Soft/sticky timing for the broadcast (Watch) layer — independent of event Upcoming/Released.
/// </summary>
public static class BroadcastWindow
{
    public static readonly TimeSpan SoftOpenBefore = TimeSpan.FromMinutes(90);
    public static readonly TimeSpan SoftCloseAfter = TimeSpan.FromHours(3);
    public static readonly TimeSpan HardMaxAfter = TimeSpan.FromHours(6);
    public static readonly TimeSpan PostEndGrace = TimeSpan.FromMinutes(15);
    public static readonly TimeSpan JustReleasedAfter = TimeSpan.FromMinutes(15);

    public enum BroadcastState
    {
        None,
        Available,
        OnAir,
    }

    /// <summary>
    /// Evaluate broadcast CTA state. <paramref name="isLiveNow"/> wins over soft close (sticky).
    /// Past hard max clears the CTA unless the stream is still live.
    /// When the probe confirms not-live with no upcoming schedule, soft stickiness
    /// ends after <see cref="PostEndGrace"/> past the calendar slot (or last on-air).
    /// </summary>
    public static BroadcastState Evaluate(
        DateTimeOffset when,
        DateTimeOffset now,
        bool isLiveNow,
        DateTimeOffset? lastOnAirAt,
        bool confirmedNotLive = false,
        DateTimeOffset? scheduledStart = null)
    {
        if (isLiveNow)
        {
            return BroadcastState.OnAir;
        }

        if (now > when + HardMaxAfter)
        {
            return BroadcastState.None;
        }

        var upcomingSchedule = scheduledStart is not null && scheduledStart.Value > now;
        if (confirmedNotLive && !upcomingSchedule)
        {
            if (lastOnAirAt is not null && now - lastOnAirAt.Value <= PostEndGrace)
            {
                return BroadcastState.Available;
            }

            // Never went live (or ended long ago): allow a short late-start grace only.
            if (now > when + PostEndGrace)
            {
                return BroadcastState.None;
            }
        }

        var inSoft = now >= when - SoftOpenBefore && now <= when + SoftCloseAfter;
        var inGrace = lastOnAirAt is not null && now - lastOnAirAt.Value <= PostEndGrace;
        if (inSoft || inGrace || upcomingSchedule)
        {
            return BroadcastState.Available;
        }

        return BroadcastState.None;
    }

    public static bool IsJustReleased(DateTimeOffset when, DateTimeOffset now)
        => now >= when && now - when <= JustReleasedAfter;
}
