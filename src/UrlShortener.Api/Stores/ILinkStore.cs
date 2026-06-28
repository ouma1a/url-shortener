using UrlShortener.Api.Models;

namespace UrlShortener.Api.Stores;

/// <summary>
/// Persistence for short links and their click analytics. Two implementations exist:
/// <see cref="InMemoryLinkStore"/> (zero-infrastructure, used by tests and local runs) and
/// <see cref="RedisLinkStore"/> (the real backing store). The API depends only on this interface.
/// </summary>
public interface ILinkStore
{
    /// <summary>Creates a link. Returns false if the code is already taken.</summary>
    Task<bool> TryCreateAsync(ShortLink link, CancellationToken ct = default);

    Task<ShortLink?> GetAsync(string code, CancellationToken ct = default);

    /// <summary>Records a click (total + per-day). Returns the new total, or null if the code is unknown.</summary>
    Task<long?> RegisterClickAsync(string code, DateTimeOffset at, CancellationToken ct = default);

    /// <summary>Per-day click counts keyed by "yyyy-MM-dd".</summary>
    Task<IReadOnlyDictionary<string, long>> GetDailyClicksAsync(string code, CancellationToken ct = default);

    Task<bool> DeleteAsync(string code, CancellationToken ct = default);

    Task<IReadOnlyCollection<ShortLink>> ListAsync(int limit, CancellationToken ct = default);
}
