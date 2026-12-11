using StackExchange.Redis;

namespace Evidentia.Common.Infrastructure.Caching;

internal static class RedisConnection
{
    // On a fresh `docker compose up` the API can race Redis. A few retries with backoff cover the
    // ordinary "Redis is a couple of seconds slow" case without hiding a Redis that is really down.
    public static ConnectionMultiplexer? ConnectWithRetry(string connectionString)
    {
        const int maxAttempts = 5;
        var delay = TimeSpan.FromSeconds(1);

        for (int attempt = 1; attempt <= maxAttempts; attempt++)
        {
            try
            {
                return ConnectionMultiplexer.Connect(connectionString);
            }
            catch (Exception ex) when (attempt < maxAttempts)
            {
                Console.Error.WriteLine(
                    $"[Startup] Redis connection attempt {attempt}/{maxAttempts} failed ({ex.Message}). Retrying in {delay.TotalSeconds}s...");
                Thread.Sleep(delay);
                delay += delay;
            }
            catch (Exception)
            {
                return null;
            }
        }

        return null;
    }
}
