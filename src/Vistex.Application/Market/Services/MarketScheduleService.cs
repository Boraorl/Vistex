using Vistex.Application.Market.Dtos;
using Vistex.Application.Market.Interfaces;
using Vistex.Domain.Enums;

namespace Vistex.Application.Market.Services;

/// <summary>
/// Lightweight exchange-hours helper (equity/BIST). Crypto is always open; FX/commodity
/// use a simplified weekday session. Not a full trading-calendar product.
/// </summary>
public sealed class MarketScheduleService : IMarketScheduleService
{
    private static readonly TimeZoneInfo Eastern = ResolveTz("America/New_York", "Eastern Standard Time");
    private static readonly TimeZoneInfo Istanbul = ResolveTz("Europe/Istanbul", "Turkey Standard Time");

    public MarketStatusDto GetStatus(AssetType assetType, DateTimeOffset utcNow)
        => assetType switch
        {
            AssetType.Crypto => new MarketStatusDto("AlwaysOpen", "Crypto", null),
            AssetType.Equity => UsEquityStatus(utcNow),
            AssetType.Bist => BistStatus(utcNow),
            AssetType.Forex => WeekdayFxStatus(utcNow),
            AssetType.Commodity => WeekdayFxStatus(utcNow), // simplified
            AssetType.Index => UsEquityStatus(utcNow),
            _ => new MarketStatusDto("Closed", "Unknown", null)
        };

    private static MarketStatusDto UsEquityStatus(DateTimeOffset utcNow)
    {
        var local = TimeZoneInfo.ConvertTime(utcNow, Eastern);
        if (IsWeekend(local.DayOfWeek))
        {
            return new MarketStatusDto("Closed", "NYSE", NextWeekdayOpen(local, Eastern, 9, 30));
        }

        var open = new TimeSpan(9, 30, 0);
        var close = new TimeSpan(16, 0, 0);
        var tod = local.TimeOfDay;

        if (tod < open)
        {
            return new MarketStatusDto("Closed", "NYSE", AtLocal(local, Eastern, open));
        }

        if (tod >= close)
        {
            return new MarketStatusDto("Closed", "NYSE", NextWeekdayOpen(local, Eastern, 9, 30));
        }

        return new MarketStatusDto("Open", "NYSE", AtLocal(local, Eastern, close));
    }

    private static MarketStatusDto BistStatus(DateTimeOffset utcNow)
    {
        var local = TimeZoneInfo.ConvertTime(utcNow, Istanbul);
        if (IsWeekend(local.DayOfWeek))
        {
            return new MarketStatusDto("Closed", "BIST", NextWeekdayOpen(local, Istanbul, 10, 0));
        }

        var open = new TimeSpan(10, 0, 0);
        var close = new TimeSpan(18, 0, 0);
        var tod = local.TimeOfDay;

        if (tod < open)
        {
            return new MarketStatusDto("Closed", "BIST", AtLocal(local, Istanbul, open));
        }

        if (tod >= close)
        {
            return new MarketStatusDto("Closed", "BIST", NextWeekdayOpen(local, Istanbul, 10, 0));
        }

        return new MarketStatusDto("Open", "BIST", AtLocal(local, Istanbul, close));
    }

    /// <summary>FX/commodity lite: open Mon–Fri, closed weekend (UTC).</summary>
    private static MarketStatusDto WeekdayFxStatus(DateTimeOffset utcNow)
    {
        var utc = utcNow.UtcDateTime;
        if (IsWeekend(utc.DayOfWeek))
        {
            var next = utc.Date.AddDays(1);
            while (IsWeekend(next.DayOfWeek))
            {
                next = next.AddDays(1);
            }

            return new MarketStatusDto(
                "Closed",
                "FX",
                new DateTimeOffset(next, TimeSpan.Zero));
        }

        // Next close ≈ Friday 21:00 UTC (approx NY 17:00) if Fri, else end of UTC day.
        DateTimeOffset nextChange;
        if (utc.DayOfWeek == DayOfWeek.Friday)
        {
            nextChange = new DateTimeOffset(utc.Date.AddHours(21), TimeSpan.Zero);
            if (utcNow >= nextChange)
            {
                return new MarketStatusDto("Closed", "FX", NextMondayUtc(utc));
            }
        }
        else
        {
            nextChange = new DateTimeOffset(utc.Date.AddDays(1), TimeSpan.Zero);
        }

        return new MarketStatusDto("Open", "FX", nextChange);
    }

    private static DateTimeOffset NextMondayUtc(DateTime utc)
    {
        var d = utc.Date.AddDays(1);
        while (d.DayOfWeek != DayOfWeek.Monday)
        {
            d = d.AddDays(1);
        }

        return new DateTimeOffset(d, TimeSpan.Zero);
    }

    private static bool IsWeekend(DayOfWeek day)
        => day is DayOfWeek.Saturday or DayOfWeek.Sunday;

    private static DateTimeOffset AtLocal(DateTimeOffset localNow, TimeZoneInfo tz, TimeSpan time)
    {
        var localDt = DateTime.SpecifyKind(localNow.DateTime.Date.Add(time), DateTimeKind.Unspecified);
        return new DateTimeOffset(localDt, tz.GetUtcOffset(localDt));
    }

    private static DateTimeOffset NextWeekdayOpen(DateTimeOffset localNow, TimeZoneInfo tz, int hour, int minute)
    {
        var day = localNow.DateTime.Date.AddDays(1);
        while (IsWeekend(day.DayOfWeek))
        {
            day = day.AddDays(1);
        }

        var localDt = DateTime.SpecifyKind(day.Add(new TimeSpan(hour, minute, 0)), DateTimeKind.Unspecified);
        return new DateTimeOffset(localDt, tz.GetUtcOffset(localDt));
    }

    private static TimeZoneInfo ResolveTz(params string[] ids)
    {
        foreach (var id in ids)
        {
            try
            {
                return TimeZoneInfo.FindSystemTimeZoneById(id);
            }
            catch (TimeZoneNotFoundException)
            {
            }
            catch (InvalidTimeZoneException)
            {
            }
        }

        return TimeZoneInfo.Utc;
    }
}
