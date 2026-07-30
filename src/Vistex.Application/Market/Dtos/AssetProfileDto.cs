namespace Vistex.Application.Market.Dtos;

/// <summary>Lite company fundamentals sourced from Finnhub's free profile endpoint.</summary>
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
