namespace UrlShortener.Api.Models;

/// <summary>A shortened link and its rolled-up click analytics.</summary>
public sealed class ShortLink
{
    public required string Code { get; init; }
    public required string LongUrl { get; init; }
    public DateTimeOffset CreatedAt { get; init; } = DateTimeOffset.UtcNow;
    public long Clicks { get; set; }
    public DateTimeOffset? LastAccessedAt { get; set; }
}
