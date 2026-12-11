namespace Evidentia.Common.Application.Caching;

// Redis-backed cache (falls back to memory when Redis is unreachable at startup).
// Keys are namespaced by module: "{module}:{entity}:{id}", e.g. "cases:case:0193...".
public interface ICacheService
{
    Task<T?> GetAsync<T>(string key, CancellationToken cancellationToken = default);

    Task SetAsync<T>(string key, T value, TimeSpan? expiration = null, CancellationToken cancellationToken = default);

    Task RemoveAsync(string key, CancellationToken cancellationToken = default);

    Task RemoveByPatternAsync(string pattern, CancellationToken cancellationToken = default);
}
