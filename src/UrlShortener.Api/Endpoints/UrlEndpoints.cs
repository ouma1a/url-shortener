using System.Text.RegularExpressions;
using Microsoft.Extensions.Options;
using UrlShortener.Api.Models;
using UrlShortener.Api.Options;
using UrlShortener.Api.Services;
using UrlShortener.Api.Stores;

namespace UrlShortener.Api.Endpoints;

public static partial class UrlEndpoints
{
    [GeneratedRegex("^[A-Za-z0-9_-]{3,32}$")]
    private static partial Regex AliasPattern();

    // Codes that would collide with real routes must not be claimable as aliases.
    private static readonly HashSet<string> Reserved =
        new(StringComparer.OrdinalIgnoreCase) { "api", "health" };

    public static IEndpointRouteBuilder MapUrlEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/health", () => Results.Ok(new { status = "ok" }));

        var api = app.MapGroup("/api/links");
        api.MapPost("/", CreateLink).RequireRateLimiting("create");
        api.MapGet("/", ListLinks);
        api.MapGet("/{code}", GetStats);
        api.MapDelete("/{code}", DeleteLink);

        // Redirect lives at the root; literal routes (/api, /health) take precedence over {code}.
        app.MapGet("/{code}", Redirect);
        return app;
    }

    private static async Task<IResult> CreateLink(
        CreateLinkRequest req,
        ILinkStore store,
        ShortCodeGenerator generator,
        IOptions<ShortenerOptions> options,
        HttpContext http,
        CancellationToken ct)
    {
        if (!IsValidHttpUrl(req.Url))
            return Results.ValidationProblem(Error("url", "url must be a valid http(s) URL."));

        var opt = options.Value;
        string code;

        if (!string.IsNullOrWhiteSpace(req.CustomAlias))
        {
            if (!AliasPattern().IsMatch(req.CustomAlias) || Reserved.Contains(req.CustomAlias))
                return Results.ValidationProblem(Error("customAlias",
                    "customAlias must be 3-32 chars of letters, digits, '-' or '_', and not a reserved word."));

            code = req.CustomAlias;
            if (!await store.TryCreateAsync(new ShortLink { Code = code, LongUrl = req.Url!.Trim() }, ct))
                return Results.Conflict(new { message = $"Alias '{code}' is already taken." });
        }
        else
        {
            var attempts = 0;
            do
            {
                code = generator.Generate(opt.CodeLength);
            }
            while (!await store.TryCreateAsync(new ShortLink { Code = code, LongUrl = req.Url!.Trim() }, ct)
                   && ++attempts < 5);

            if (attempts >= 5)
                return Results.Problem("Could not allocate a unique short code; please retry.");
        }

        var created = await store.GetAsync(code, ct);
        return Results.Created($"/api/links/{code}",
            new CreateLinkResponse(code, BuildShortUrl(opt, http, code), created!.LongUrl, created.CreatedAt));
    }

    private static async Task<IResult> Redirect(string code, ILinkStore store, CancellationToken ct)
    {
        var link = await store.GetAsync(code, ct);
        if (link is null) return Results.NotFound();

        await store.RegisterClickAsync(code, DateTimeOffset.UtcNow, ct);
        return Results.Redirect(link.LongUrl, permanent: false);
    }

    private static async Task<IResult> GetStats(string code, ILinkStore store, CancellationToken ct)
    {
        var link = await store.GetAsync(code, ct);
        if (link is null) return Results.NotFound();

        var daily = await store.GetDailyClicksAsync(code, ct);
        return Results.Ok(new LinkStatsResponse(
            link.Code, link.LongUrl, link.Clicks, link.CreatedAt, link.LastAccessedAt, daily));
    }

    private static async Task<IResult> ListLinks(ILinkStore store, CancellationToken ct, int limit = 100)
    {
        var links = await store.ListAsync(Math.Clamp(limit, 1, 500), ct);
        var empty = new Dictionary<string, long>();
        return Results.Ok(links.Select(l => new LinkStatsResponse(
            l.Code, l.LongUrl, l.Clicks, l.CreatedAt, l.LastAccessedAt, empty)));
    }

    private static async Task<IResult> DeleteLink(string code, ILinkStore store, CancellationToken ct) =>
        await store.DeleteAsync(code, ct) ? Results.NoContent() : Results.NotFound();

    private static IDictionary<string, string[]> Error(string field, string message) =>
        new Dictionary<string, string[]> { [field] = new[] { message } };

    private static bool IsValidHttpUrl(string? url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri) &&
        (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);

    private static string BuildShortUrl(ShortenerOptions opt, HttpContext http, string code)
    {
        var baseUrl = string.IsNullOrWhiteSpace(opt.BaseUrl)
            ? $"{http.Request.Scheme}://{http.Request.Host}"
            : opt.BaseUrl.TrimEnd('/');
        return $"{baseUrl}/{code}";
    }
}
