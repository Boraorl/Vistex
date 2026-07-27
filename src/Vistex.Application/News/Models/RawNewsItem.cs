namespace Vistex.Application.News.Models;

public sealed record RawNewsItem(
    string Title,
    string Url,
    string Source,
    DateTimeOffset PublishedAt,
    string? Summary = null,
    string? ImageUrl = null);
