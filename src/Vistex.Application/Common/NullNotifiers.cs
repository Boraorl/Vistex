using Vistex.Application.Market.Dtos;
using Vistex.Application.Market.Interfaces;
using Vistex.Application.News.Dtos;
using Vistex.Application.News.Interfaces;

namespace Vistex.Application.Common;

public sealed class NullMarketQuoteNotifier : IMarketQuoteNotifier
{
    public Task NotifyQuotesUpdatedAsync(
        IReadOnlyList<QuoteDto> quotes,
        CancellationToken cancellationToken = default)
        => Task.CompletedTask;
}

public sealed class NullNewsUpdateNotifier : INewsUpdateNotifier
{
    public Task NotifyNewsUpdatedAsync(
        IReadOnlyList<NewsArticleDto> articles,
        CancellationToken cancellationToken = default)
        => Task.CompletedTask;
}
