using Vistex.Application.Market.Services;
using Vistex.Domain.Enums;

namespace Vistex.UnitTests.Market;

public sealed class MarketScheduleServiceTests
{
    private readonly MarketScheduleService _sut = new();

    [Fact]
    public void Crypto_is_always_open()
    {
        var status = _sut.GetStatus(AssetType.Crypto, DateTimeOffset.Parse("2026-07-27T15:00:00Z"));
        Assert.Equal("AlwaysOpen", status.Status);
        Assert.Equal("Crypto", status.Venue);
        Assert.Null(status.NextChangeAt);
    }

    [Fact]
    public void Us_equity_open_during_ny_session()
    {
        // Monday 15:00 UTC = 11:00 ET (EDT in July)
        var status = _sut.GetStatus(AssetType.Equity, DateTimeOffset.Parse("2026-07-27T15:00:00Z"));
        Assert.Equal("Open", status.Status);
        Assert.Equal("NYSE", status.Venue);
    }

    [Fact]
    public void Us_equity_closed_on_weekend()
    {
        var status = _sut.GetStatus(AssetType.Equity, DateTimeOffset.Parse("2026-07-25T15:00:00Z")); // Saturday
        Assert.Equal("Closed", status.Status);
        Assert.NotNull(status.NextChangeAt);
    }

    [Fact]
    public void Bist_open_during_istanbul_session()
    {
        // Monday 10:00 UTC = 13:00 Istanbul (TRT UTC+3)
        var status = _sut.GetStatus(AssetType.Bist, DateTimeOffset.Parse("2026-07-27T10:00:00Z"));
        Assert.Equal("Open", status.Status);
        Assert.Equal("BIST", status.Venue);
    }
}
