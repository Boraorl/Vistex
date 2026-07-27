using Vistex.Application.Calendar.Dtos;
using Vistex.Application.Market.Catalog;
using Vistex.Domain.Enums;

namespace Vistex.Application.Calendar.Rules;

public sealed class CryptoRule : ICalendarRelevanceRule
{
    public string Name => "CryptoRule";

    private static readonly string[] Keywords =
    [
        "bitcoin", "crypto", "ethereum", "halving", "etf", "sec", "digital asset", "btc"
    ];

    public int Evaluate(AssetDefinition asset, EconomicEventDto evt, DateTimeOffset now)
    {
        if (asset.Type != AssetType.Crypto)
        {
            return 0;
        }

        if (evt.EventType == EconomicEventType.Crypto)
        {
            return 35;
        }

        var title = evt.Title.ToLowerInvariant();
        if (Keywords.Any(k => title.Contains(k, StringComparison.Ordinal)))
        {
            return 35;
        }

        return 0;
    }
}
