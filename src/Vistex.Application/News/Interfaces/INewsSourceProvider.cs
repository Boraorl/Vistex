using Vistex.Application.News.Models;

namespace Vistex.Application.News.Interfaces;

public interface INewsSourceProvider
{
    string Name { get; }

    Task<IReadOnlyList<RawNewsItem>> FetchAsync(CancellationToken cancellationToken = default);
}
