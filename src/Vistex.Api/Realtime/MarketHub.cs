using Microsoft.AspNetCore.SignalR;
using Vistex.Application.Market.Dtos;
using Vistex.Application.Market.Interfaces;
using Vistex.Application.News.Dtos;
using Vistex.Application.News.Interfaces;

namespace Vistex.Api.Realtime;

public sealed class MarketHub : Hub
{
    public const string QuotesUpdated = "quotesUpdated";
    public const string NewsUpdated = "newsUpdated";
}

public sealed class SignalRMarketQuoteNotifier(IHubContext<MarketHub> hub) : IMarketQuoteNotifier
{
    public Task NotifyQuotesUpdatedAsync(
        IReadOnlyList<QuoteDto> quotes,
        CancellationToken cancellationToken = default)
        => hub.Clients.All.SendAsync(MarketHub.QuotesUpdated, quotes, cancellationToken);
}

public sealed class SignalRNewsUpdateNotifier(IHubContext<MarketHub> hub) : INewsUpdateNotifier
{
    public Task NotifyNewsUpdatedAsync(
        IReadOnlyList<NewsArticleDto> articles,
        CancellationToken cancellationToken = default)
        => hub.Clients.All.SendAsync(MarketHub.NewsUpdated, articles, cancellationToken);
}
