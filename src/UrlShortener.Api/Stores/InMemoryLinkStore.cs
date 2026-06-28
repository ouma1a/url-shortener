using System.Collections.Concurrent;
using UrlShortener.Api.Models;

namespace UrlShortener.Api.Stores;

/// <summary>In-memory link store. Thread-safe, zero-dependency — used for tests and local runs.</summary>
public sealed class InMemoryLinkStore : ILinkStore
{
    private readonly ConcurrentDictionary<string, ShortLink> _links = new();
    private readonly ConcurrentDictionary<string, ConcurrentDictionary<string, long>> _daily = new();

    public Task<bool> TryCreateAsync(ShortLink link, CancellationToken ct = default) =>
        Task.FromResult(_links.TryAdd(link.Code, link));

    public Task<ShortLink?> GetAsync(string code, CancellationToken ct = default) =>
        Task.FromResult(_links.TryGetValue(code, out var link) ? link : null);

    public Task<long?> RegisterClickAsync(string code, DateTimeOffset at, CancellationToken ct = default)
    {
        if (!_links.TryGetValue(code, out var link))
            return Task.FromResult<long?>(null);

        long total;
        lock (link) // guard the read-modify-write on the mutable counter
        {
            total = ++link.Clicks;
            link.LastAccessedAt = at;
        }

        var day = at.UtcDateTime.ToString("yyyy-MM-dd");
        _daily.GetOrAdd(code, _ => new()).AddOrUpdate(day, 1, (_, c) => c + 1);
        return Task.FromResult<long?>(total);
    }

    public Task<IReadOnlyDictionary<string, long>> GetDailyClicksAsync(string code, CancellationToken ct = default)
    {
        IReadOnlyDictionary<string, long> result = _daily.TryGetValue(code, out var bucket)
            ? new Dictionary<string, long>(bucket)
            : new Dictionary<string, long>();
        return Task.FromResult(result);
    }

    public Task<bool> DeleteAsync(string code, CancellationToken ct = default)
    {
        _daily.TryRemove(code, out _);
        return Task.FromResult(_links.TryRemove(code, out _));
    }

    public Task<IReadOnlyCollection<ShortLink>> ListAsync(int limit, CancellationToken ct = default)
    {
        IReadOnlyCollection<ShortLink> result = _links.Values
            .OrderByDescending(l => l.CreatedAt)
            .Take(limit)
            .ToArray();
        return Task.FromResult(result);
    }
}
