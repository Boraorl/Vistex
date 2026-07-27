using Vistex.Domain.Enums;

namespace Vistex.Application.Market.Catalog;

public sealed record AssetDefinition(
    string Symbol,
    string Name,
    AssetType Type,
    string BaseCurrency,
    string QuoteCurrency);
