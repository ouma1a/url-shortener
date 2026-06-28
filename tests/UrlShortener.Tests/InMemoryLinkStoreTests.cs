using UrlShortener.Api.Models;
using UrlShortener.Api.Stores;

namespace UrlShortener.Tests;

public class InMemoryLinkStoreTests
{
    private readonly InMemoryLinkStore _store = new();

    private static ShortLink Link(string code = "abc123", string url = "https://example.com") =>
        new() { Code = code, LongUrl = url };

    [Fact]
    public async Task Create_Then_Get_RoundTrips()
    {
        Assert.True(await _store.TryCreateAsync(Link()));
        var link = await _store.GetAsync("abc123");
        Assert.NotNull(link);
        Assert.Equal("https://example.com", link!.LongUrl);
    }

    [Fact]
    public async Task Create_RejectsDuplicateCode()
    {
        Assert.True(await _store.TryCreateAsync(Link()));
        Assert.False(await _store.TryCreateAsync(Link(url: "https://other.com")));
    }

    [Fact]
    public async Task RegisterClick_IncrementsTotalAndDaily()
    {
        await _store.TryCreateAsync(Link());
        var at = new DateTimeOffset(2026, 6, 28, 10, 0, 0, TimeSpan.Zero);

        Assert.Equal(1, await _store.RegisterClickAsync("abc123", at));
        Assert.Equal(2, await _store.RegisterClickAsync("abc123", at));

        var link = await _store.GetAsync("abc123");
        Assert.Equal(2, link!.Clicks);
        Assert.Equal(at, link.LastAccessedAt);

        var daily = await _store.GetDailyClicksAsync("abc123");
        Assert.Equal(2, daily["2026-06-28"]);
    }

    [Fact]
    public async Task RegisterClick_ReturnsNullForUnknownCode()
    {
        Assert.Null(await _store.RegisterClickAsync("missing", DateTimeOffset.UtcNow));
    }

    [Fact]
    public async Task RegisterClick_IsThreadSafe()
    {
        await _store.TryCreateAsync(Link());
        var at = DateTimeOffset.UtcNow;

        await Task.WhenAll(Enumerable.Range(0, 500)
            .Select(_ => _store.RegisterClickAsync("abc123", at)));

        var link = await _store.GetAsync("abc123");
        Assert.Equal(500, link!.Clicks);
    }

    [Fact]
    public async Task Delete_RemovesLinkAndAnalytics()
    {
        await _store.TryCreateAsync(Link());
        await _store.RegisterClickAsync("abc123", DateTimeOffset.UtcNow);

        Assert.True(await _store.DeleteAsync("abc123"));
        Assert.Null(await _store.GetAsync("abc123"));
        Assert.Empty(await _store.GetDailyClicksAsync("abc123"));
        Assert.False(await _store.DeleteAsync("abc123"));
    }

    [Fact]
    public async Task List_ReturnsNewestFirst_RespectingLimit()
    {
        for (var i = 0; i < 5; i++)
        {
            await _store.TryCreateAsync(new ShortLink
            {
                Code = $"c{i}",
                LongUrl = "https://example.com",
                CreatedAt = DateTimeOffset.UtcNow.AddSeconds(i)
            });
        }

        var list = await _store.ListAsync(3);
        Assert.Equal(3, list.Count);
        Assert.Equal("c4", list.First().Code); // newest first
    }
}
