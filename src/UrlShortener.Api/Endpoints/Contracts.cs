namespace UrlShortener.Api.Endpoints;

public sealed record CreateLinkRequest(string? Url, string? CustomAlias);

public sealed record CreateLinkResponse(string Code, string ShortUrl, string LongUrl, DateTimeOffset CreatedAt);

public sealed record LinkStatsResponse(
    string Code,
    string LongUrl,
    long Clicks,
    DateTimeOffset CreatedAt,
    DateTimeOffset? LastAccessedAt,
    IReadOnlyDictionary<string, long> ClicksByDay);
