using Evidentia.Common.Application.Authentication;
using Evidentia.Common.Application.Caching;
using Evidentia.Common.Application.Clock;
using Evidentia.Common.Application.Data;
using Evidentia.Common.Application.EventBus;
using Evidentia.Common.Application.Messaging;
using Evidentia.Common.Application.Realtime;
using Evidentia.Common.Infrastructure.Authentication;
using Evidentia.Common.Infrastructure.Aws;
using Evidentia.Common.Infrastructure.Caching;
using Evidentia.Common.Infrastructure.Clock;
using Evidentia.Common.Infrastructure.Data;
using Evidentia.Common.Infrastructure.Interceptors;
using Evidentia.Common.Infrastructure.Messaging;
using Evidentia.Common.Infrastructure.Realtime;
using Evidentia.Common.Infrastructure.Storage;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Npgsql;
using StackExchange.Redis;

namespace Evidentia.Common.Infrastructure;

public static class InfrastructureConfiguration
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration,
        string databaseConnectionString,
        string redisConnectionString)
    {
        services.AddHttpContextAccessor();

        services.TryAddSingleton(_ => new NpgsqlDataSourceBuilder(databaseConnectionString).Build());
        services.TryAddScoped<IDbConnectionFactory, DbConnectionFactory>();

        services.TryAddSingleton<PublishDomainEventsInterceptor>();
        services.TryAddSingleton<AuditableEntitySaveChangesInterceptor>();

        services.TryAddSingleton<IDateTimeProvider, DateTimeProvider>();

        IConnectionMultiplexer? connectionMultiplexer = RedisConnection.ConnectWithRetry(redisConnectionString);

        if (connectionMultiplexer is not null)
        {
            services.TryAddSingleton(connectionMultiplexer);
            services.AddStackExchangeRedisCache(options =>
                options.ConnectionMultiplexerFactory = () => Task.FromResult(connectionMultiplexer));
        }
        else
        {
            // Loud on purpose: without Redis the cache lives in this process only and SignalR
            // events reach only the clients connected to this instance.
            Console.Error.WriteLine(
                "[Startup] Could not connect to Redis after retrying - falling back to an in-memory cache " +
                "and a single-instance SignalR (no backplane).");

            services.AddDistributedMemoryCache();
        }

        services.TryAddSingleton<ICacheService>(sp => new CacheService(
            sp.GetRequiredService<IDistributedCache>(),
            sp.GetService<IConnectionMultiplexer>()));

        // Keys that encrypt the session cookie. In Redis they are shared by every instance and
        // survive restarts; without Redis (development only) sessions end when the API restarts.
        IDataProtectionBuilder dataProtection = services.AddDataProtection().SetApplicationName("evidentia");

        if (connectionMultiplexer is not null)
        {
            dataProtection.PersistKeysToStackExchangeRedis(connectionMultiplexer, "evidentia:data-protection-keys");
        }

        services.TryAddScoped<ICurrentUser, CurrentUser>();

        services.AddRealtime(connectionMultiplexer);
        services.TryAddSingleton<ICaseEventPublisher, SignalRCaseEventPublisher>();

        services.AddAws(configuration);
        services.AddFileStorage(configuration);

        services.TryAddScoped<IEventBus, EventBus.EventBus>();
        services.TryAddScoped<ISender, Sender>();
        services.TryAddScoped<IMessageScheduler, MessageScheduler>();

        services.AddHealthChecks()
            .AddNpgSql(databaseConnectionString, name: "postgres")
            .AddRedis(redisConnectionString, name: "redis");

        return services;
    }
}
