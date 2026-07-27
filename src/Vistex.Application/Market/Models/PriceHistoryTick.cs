namespace Vistex.Application.Market.Models;

/// <summary>A raw price observation to be bucketed into a 1-minute close.</summary>
public sealed record PriceHistoryTick(string Symbol, decimal Price, DateTimeOffset QuotedAt);
