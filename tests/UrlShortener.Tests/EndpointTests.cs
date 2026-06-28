using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using UrlShortener.Api.Endpoints;

namespace UrlShortener.Tests;

public class EndpointTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;

    public EndpointTests(WebApplicationFactory<Program> factory)
    {
        // High rate limit so functional tests aren't throttled (no Redis configured -> in-memory store).
        _factory = factory.WithWebHostBuilder(b =>
            b.UseSetting("Shortener:RatePermitPerMinute", "1000"));
    }

    private HttpClient Client(bool followRedirects = true) =>
        _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = followRedirects });

    [Fact]
    public async Task Health_ReturnsOk()
    {
        var res = await Client().GetAsync("/health");
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
    }

    [Fact]
    public async Task Create_ThenRedirect_IncrementsClicks()
    {
        var client = Client(followRedirects: false);

        var create = await client.PostAsJsonAsync("/api/links",
            new CreateLinkRequest("https://example.com/page", null));
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        var created = await create.Content.ReadFromJsonAsync<CreateLinkResponse>();
        Assert.NotNull(created);

        var redirect = await client.GetAsync($"/{created!.Code}");
        Assert.Equal(HttpStatusCode.Found, redirect.StatusCode); // 302
        Assert.Equal("https://example.com/page", redirect.Headers.Location!.ToString());

        var stats = await client.GetFromJsonAsync<LinkStatsResponse>($"/api/links/{created.Code}");
        Assert.Equal(1, stats!.Clicks);
        Assert.NotNull(stats.LastAccessedAt);
    }

    [Fact]
    public async Task Create_RejectsInvalidUrl()
    {
        var res = await Client().PostAsJsonAsync("/api/links",
            new CreateLinkRequest("not-a-url", null));
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
    }

    [Fact]
    public async Task Create_CustomAlias_ConflictsOnReuse()
    {
        var client = Client();
        var alias = "my-link";

        var first = await client.PostAsJsonAsync("/api/links",
            new CreateLinkRequest("https://example.com", alias));
        Assert.Equal(HttpStatusCode.Created, first.StatusCode);

        var second = await client.PostAsJsonAsync("/api/links",
            new CreateLinkRequest("https://example.org", alias));
        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
    }

    [Fact]
    public async Task Create_RejectsReservedAlias()
    {
        var res = await Client().PostAsJsonAsync("/api/links",
            new CreateLinkRequest("https://example.com", "api"));
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
    }

    [Fact]
    public async Task Redirect_UnknownCode_Returns404()
    {
        var res = await Client(followRedirects: false).GetAsync("/doesnotexist");
        Assert.Equal(HttpStatusCode.NotFound, res.StatusCode);
    }

    [Fact]
    public async Task Delete_RemovesLink()
    {
        var client = Client();
        var created = await (await client.PostAsJsonAsync("/api/links",
            new CreateLinkRequest("https://example.com", null)))
            .Content.ReadFromJsonAsync<CreateLinkResponse>();

        var del = await client.DeleteAsync($"/api/links/{created!.Code}");
        Assert.Equal(HttpStatusCode.NoContent, del.StatusCode);

        var stats = await client.GetAsync($"/api/links/{created.Code}");
        Assert.Equal(HttpStatusCode.NotFound, stats.StatusCode);
    }

    [Fact]
    public async Task Create_IsRateLimited()
    {
        // Dedicated factory with a tiny limit; the partition key is the (shared) test client IP.
        using var factory = _factory.WithWebHostBuilder(b =>
            b.UseSetting("Shortener:RatePermitPerMinute", "3"));
        var client = factory.CreateClient();

        var statuses = new List<HttpStatusCode>();
        for (var i = 0; i < 5; i++)
        {
            var res = await client.PostAsJsonAsync("/api/links",
                new CreateLinkRequest("https://example.com", null));
            statuses.Add(res.StatusCode);
        }

        Assert.Equal(3, statuses.Count(s => s == HttpStatusCode.Created));
        Assert.Contains(HttpStatusCode.TooManyRequests, statuses);
    }
}
