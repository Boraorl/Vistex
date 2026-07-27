using Vistex.Application.News.Dtos;

namespace Vistex.Application.News.Interfaces;

public interface INewsUpdateNotifier
{
    Task NotifyNewsUpdatedAsync(
        IReadOnlyList<NewsArticleDto> articles,
        CancellationToken cancellationToken = default);
}
