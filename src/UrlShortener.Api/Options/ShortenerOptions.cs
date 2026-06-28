namespace UrlShortener.Api.Options;

/// <summary>Tunable behaviour, bound from the "Shortener" configuration section.</summary>
public sealed class ShortenerOptions
{
    public const string SectionName = "Shortener";

    /// <summary>Number of base62 characters in a generated short code.</summary>
    public int CodeLength { get; set; } = 7;

    /// <summary>Base for the returned short URL (e.g. "https://sho.rt"). If empty, derived from the request.</summary>
    public string? BaseUrl { get; set; }

    /// <summary>Allowed POST /api/links requests per minute, per client IP.</summary>
    public int RatePermitPerMinute { get; set; } = 20;
}
