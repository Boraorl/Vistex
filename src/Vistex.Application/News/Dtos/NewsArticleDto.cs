namespace Vistex.Application.News.Dtos;

public sealed record NewsSourceRefDto(
    string Source,
    string Url,
    DateTimeOffset? PublishedAt = null);

public sealed record NewsArticleDto(
    Guid Id,
    string Title,
    string Url,
    string Source,
    DateTimeOffset PublishedAt,
    string? Summary = null,
    string? ImageUrl = null,
    int SourceCount = 1,
    IReadOnlyList<NewsSourceRefDto>? AlsoReportedBy = null,
    string? Category = null,
    string? Importance = null,
    string? Sentiment = null,
    decimal? CategoryConfidence = null,
    decimal? ImportanceConfidence = null,
    decimal? SentimentConfidence = null,
    decimal? SourceReliability = null,
    IReadOnlyList<string>? Symbols = null);

public sealed record NewsArticleDetailDto(
    Guid Id,
    string Title,
    string Url,
    string Source,
    DateTimeOffset PublishedAt,
    string? Summary,
    string? ContentHtml,
    string? ImageUrl,
    int SourceCount = 1,
    IReadOnlyList<NewsSourceRefDto>? AlsoReportedBy = null,
    string? Category = null,
    string? Importance = null,
    string? Sentiment = null,
    decimal? CategoryConfidence = null,
    decimal? ImportanceConfidence = null,
    decimal? SentimentConfidence = null,
    decimal? SourceReliability = null,
    IReadOnlyList<string>? Symbols = null);

public sealed record NewsImpactDto(
    string Symbol,
    int ArticleCount);
