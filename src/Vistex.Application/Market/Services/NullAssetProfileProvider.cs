using Vistex.Application.Market.Dtos;
using Vistex.Application.Market.Interfaces;

namespace Vistex.Application.Market.Services;

/// <summary>
/// No-op profile provider for the "Testing" environment (no Finnhub key/HTTP).
/// Also lets minimal API resolve this parameter as a DI service instead of
/// (mis)inferring it as a request body, since the type must be registered
/// somewhere for <c>IServiceProviderIsService</c> to recognize it.
/// </summary>
public sealed class NullAssetProfileProvider : IAssetProfileProvider
{
    public Task<AssetProfileDto?> GetProfileAsync(string symbol, CancellationToken cancellationToken = default)
        => Task.FromResult<AssetProfileDto?>(null);
}
