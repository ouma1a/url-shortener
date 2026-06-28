using StackExchange.Redis;
using UrlShortener.Api.Models;

namespace UrlShortener.Api.Stores;

/// <summary>
/// Redis-backed link store. Each link is a hash (<c>link:{code}</c>); a sorted set (<c>links</c>)
/// indexes codes by creation time for listing; a per-link hash (<c>clicks:{code}</c>) holds the
/// per-day counters. Creation is a transaction guarded by <c>KeyNotExists</c> so two callers can't
/// claim the same code.
/// </summary>
public sealed class RedisLinkStore : ILinkStore
{
    private readonly IDatabase _db;

    public RedisLinkStore(IConnectionMultiplexer redis) => _db = redis.GetDatabase();

    private const string IndexKey = "links";
    private static string LinkKey(string code) => $"link:{code}";
    private static string DailyKey(string code) => $"clicks:{code}";

    public async Task<bool> TryCreateAsync(ShortLink link, CancellationToken ct = default)
    {
        var key = LinkKey(link.Code);
        var tran = _db.CreateTransaction();
        tran.AddCondition(Condition.KeyNotExists(key));
        _ = tran.HashSetAsync(key, new HashEntry[]
        {
            new("url", link.LongUrl),
            new("createdAt", link.CreatedAt.ToUnixTimeMilliseconds()),
            new("clicks", 0),
        });
        _ = tran.SortedSetAddAsync(IndexKey, link.Code, link.CreatedAt.ToUnixTimeMilliseconds());
        return await tran.ExecuteAsync();
    }

    public async Task<ShortLink?> GetAsync(string code, CancellationToken ct = default)
    {
        var entries = await _db.HashGetAllAsync(LinkKey(code));
        return entries.Length == 0 ? null : Map(code, entries);
    }

    public async Task<long?> RegisterClickAsync(string code, DateTimeOffset at, CancellationToken ct = default)
    {
        if (!await _db.KeyExistsAsync(LinkKey(code)))
            return null;

        var total = await _db.HashIncrementAsync(LinkKey(code), "clicks");
        await _db.HashSetAsync(LinkKey(code), "lastAccessedAt", at.ToUnixTimeMilliseconds());
        await _db.HashIncrementAsync(DailyKey(code), at.UtcDateTime.ToString("yyyy-MM-dd"));
        return total;
    }

    public async Task<IReadOnlyDictionary<string, long>> GetDailyClicksAsync(string code, CancellationToken ct = default)
    {
        var entries = await _db.HashGetAllAsync(DailyKey(code));
        return entries.ToDictionary(e => e.Name.ToString(), e => (long)e.Value);
    }

    public async Task<bool> DeleteAsync(string code, CancellationToken ct = default)
    {
        await _db.KeyDeleteAsync(DailyKey(code));
        await _db.SortedSetRemoveAsync(IndexKey, code);
        return await _db.KeyDeleteAsync(LinkKey(code));
    }

    public async Task<IReadOnlyCollection<ShortLink>> ListAsync(int limit, CancellationToken ct = default)
    {
        var codes = await _db.SortedSetRangeByRankAsync(IndexKey, 0, limit - 1, Order.Descending);
        var links = new List<ShortLink>(codes.Length);
        foreach (var code in codes)
        {
            var link = await GetAsync(code.ToString(), ct);
            if (link is not null) links.Add(link);
        }
        return links;
    }

    private static ShortLink Map(string code, HashEntry[] entries)
    {
        var map = entries.ToDictionary(e => e.Name.ToString(), e => e.Value);
        return new ShortLink
        {
            Code = code,
            LongUrl = map.TryGetValue("url", out var u) ? u.ToString() : string.Empty,
            CreatedAt = map.TryGetValue("createdAt", out var ca)
                ? DateTimeOffset.FromUnixTimeMilliseconds((long)ca) : default,
            Clicks = map.TryGetValue("clicks", out var c) ? (long)c : 0,
            LastAccessedAt = map.TryGetValue("lastAccessedAt", out var la)
                ? DateTimeOffset.FromUnixTimeMilliseconds((long)la) : null,
        };
    }
}
