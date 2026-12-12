using System.Text.Json;
using Evidentia.Common.Application.Caching;
using Microsoft.Extensions.Caching.Distributed;
using StackExchange.Redis;

namespace Evidentia.Common.Infrastructure.Caching;

internal sealed class CacheService(IDistributedCache cache, IConnectionMultiplexer? connectionMultiplexer) : ICacheService
{
    public async Task<T?> GetAsync<T>(string key, CancellationToken cancellationToken = default)
    {
        byte[]? bytes = await cache.GetAsync(key, cancellationToken);

        return bytes is null ? default : JsonSerializer.Deserialize<T>(bytes);
    }

    public Task SetAsync<T>(string key, T value, TimeSpan? expiration = null, CancellationToken cancellationToken = default)
    {
        byte[] bytes = JsonSerializer.SerializeToUtf8Bytes(value);

        return cache.SetAsync(key, bytes, CacheOptions.Create(expiration), cancellationToken);
    }

    public Task RemoveAsync(string key, CancellationToken cancellationToken = default) =>
        cache.RemoveAsync(key, cancellationToken);

    // Only meaningful with Redis: the in-memory fallback cannot enumerate its keys.
    public async Task RemoveByPatternAsync(string pattern, CancellationToken cancellationToken = default)
    {
        if (connectionMultiplexer is null)
        {
            return;
        }

        foreach (IServer server in connectionMultiplexer.GetServers())
        {
            await foreach (RedisKey key in server.KeysAsync(pattern: pattern).WithCancellation(cancellationToken))
            {
                await cache.RemoveAsync(key!, cancellationToken);
            }
        }
    }
}
