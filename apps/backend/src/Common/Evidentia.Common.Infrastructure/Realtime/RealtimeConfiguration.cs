using Evidentia.Common.Infrastructure.Serialization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.DependencyInjection;
using StackExchange.Redis;

namespace Evidentia.Common.Infrastructure.Realtime;

public static class RealtimeConfiguration
{
    internal static IServiceCollection AddRealtime(this IServiceCollection services, IConnectionMultiplexer? connectionMultiplexer)
    {
        ISignalRServerBuilder signalR = services
            .AddSignalR()
            .AddJsonProtocol(options => JsonDefaults.Configure(options.PayloadSerializerOptions));

        // Redis backplane: a group send on one API instance reaches the clients connected to any
        // instance. Without Redis (startup fallback) SignalR still works for a single instance.
        if (connectionMultiplexer is not null)
        {
            signalR.AddStackExchangeRedis(connectionMultiplexer.Configuration, options =>
                options.Configuration.ChannelPrefix = RedisChannel.Literal("evidentia"));
        }

        return services;
    }

    public static IEndpointRouteBuilder MapRealtimeHubs(this IEndpointRouteBuilder app)
    {
        // Signed-in users only (explicit, though the fallback policy already requires it).
        app.MapHub<CaseEventsHub>(CaseEventsHub.Route).RequireAuthorization();

        return app;
    }
}
