using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http.Resilience;

namespace Evidentia.Common.Infrastructure.Http;

// Where an engine lives and how long one call may take. AttemptTimeout is per attempt.
public sealed record EngineHttpClientSettings(Uri BaseAddress, TimeSpan AttemptTimeout, int MaxRetryAttempts);

public static class EngineHttpClientExtensions
{
    // Engine calls run inside a Wolverine handler, which is cancelled after 15 minutes
    // (DefaultExecutionTimeout in Program.cs). One call, retries included, must end before that.
    public static readonly TimeSpan MaxCallDuration = TimeSpan.FromMinutes(14);

    // Typed client of an engine (document-engine, ai-engine): base address, retries of transient
    // errors (5xx, network, timeouts), circuit breaker, and every timeout in the resilience
    // pipeline. The pipeline's defaults (10 s per attempt, 30 s in total) would cut any real
    // engine call.
    public static void AddEngineHttpClient<TClient, TImplementation>(
        this IServiceCollection services,
        Func<IServiceProvider, EngineHttpClientSettings> settings)
        where TClient : class
        where TImplementation : class, TClient
    {
        services.AddHttpClient<TClient, TImplementation>((sp, http) =>
            {
                // With the trailing slash, relative paths ("extract") keep the engine's base path.
                http.BaseAddress = new Uri($"{settings(sp).BaseAddress.AbsoluteUri.TrimEnd('/')}/");
                http.Timeout = Timeout.InfiniteTimeSpan;
            })
            .AddStandardResilienceHandler()
            .Configure((HttpStandardResilienceOptions resilience, IServiceProvider sp) =>
            {
                EngineHttpClientSettings engine = settings(sp);

                if (engine.AttemptTimeout >= MaxCallDuration)
                {
                    throw new InvalidOperationException(
                        $"An engine attempt timeout must be shorter than {MaxCallDuration.TotalMinutes} minutes.");
                }

                TimeSpan total = engine.AttemptTimeout * (engine.MaxRetryAttempts + 1) + TimeSpan.FromMinutes(1);

                resilience.AttemptTimeout.Timeout = engine.AttemptTimeout;
                resilience.Retry.MaxRetryAttempts = engine.MaxRetryAttempts;

                // A retry after a slow failure gets only what is left of the total.
                resilience.TotalRequestTimeout.Timeout = total < MaxCallDuration ? total : MaxCallDuration;

                // Polly requires the breaker's window to be at least twice the attempt timeout.
                resilience.CircuitBreaker.SamplingDuration = engine.AttemptTimeout * 2;
            });
    }
}
