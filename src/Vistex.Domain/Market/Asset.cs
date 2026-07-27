using Vistex.Domain.Common;
using Vistex.Domain.Enums;

namespace Vistex.Domain.Market;

public sealed class Asset : Entity
{
    public string Symbol { get; private set; } = string.Empty;
    public string Name { get; private set; } = string.Empty;
    public AssetType Type { get; private set; }
    public string BaseCurrency { get; private set; } = string.Empty;
    public string QuoteCurrency { get; private set; } = string.Empty;
    public bool IsActive { get; private set; } = true;

    private Asset()
    {
    }

    public static Asset Create(
        string symbol,
        string name,
        AssetType type,
        string baseCurrency,
        string quoteCurrency)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(symbol);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        return new Asset
        {
            Symbol = symbol.Trim().ToUpperInvariant(),
            Name = name.Trim(),
            Type = type,
            BaseCurrency = baseCurrency.Trim().ToUpperInvariant(),
            QuoteCurrency = quoteCurrency.Trim().ToUpperInvariant()
        };
    }
}
