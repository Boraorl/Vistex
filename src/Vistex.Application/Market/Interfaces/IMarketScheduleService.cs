using Vistex.Application.Market.Dtos;
using Vistex.Domain.Enums;

namespace Vistex.Application.Market.Interfaces;

public interface IMarketScheduleService
{
    /// <summary>
    /// Deterministic session status for an asset class. No countdown strings —
    /// UI formats <c>NextChangeAt</c> locally.
    /// </summary>
    MarketStatusDto GetStatus(AssetType assetType, DateTimeOffset utcNow);
}
