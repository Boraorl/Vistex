namespace Vistex.Application.Market.Dtos;

/// <summary>
/// Lite company fundamentals — enough to give an equity some context on its
/// asset detail page (industry, exchange, market cap, logo). Not a substitute
/// for a real fundamentals provider; sourced from Finnhub's free profile endpoint.
/// </summary>
public sealed record AssetProfileDto(
    string Symbol,
    string Name,
    string? Industry,
    string? Exchange,
    string? Country,
    string? WebUrl,
    string? LogoUrl,
    decimal? MarketCapUsd,
    string? Ipo,
    string? Currency);
