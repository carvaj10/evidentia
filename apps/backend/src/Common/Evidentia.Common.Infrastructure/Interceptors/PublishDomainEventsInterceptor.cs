using System.Runtime.CompilerServices;
using Evidentia.Common.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Wolverine;

namespace Evidentia.Common.Infrastructure.Interceptors;

// Publishes the domain events raised by entities once SaveChanges has committed.
public sealed class PublishDomainEventsInterceptor(IServiceScopeFactory serviceScopeFactory) : SaveChangesInterceptor
{
    // When SavedChangesAsync runs, EF has already DETACHED every entity that was Deleted, so
    // ChangeTracker no longer sees it and the events it raised right before being removed would
    // be lost. They are captured before the save and merged back afterwards. Keyed weakly by
    // DbContext because this interceptor is a singleton shared by every module and request.
    private readonly ConditionalWeakTable<DbContext, List<Entity>> _deletedEntitiesByContext = [];

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        if (eventData.Context is not null)
        {
            var deletedEntities = eventData.Context
                .ChangeTracker
                .Entries<Entity>()
                .Where(entry => entry.State == EntityState.Deleted && entry.Entity.DomainEvents.Count > 0)
                .Select(entry => entry.Entity)
                .ToList();

            _deletedEntitiesByContext.AddOrUpdate(eventData.Context, deletedEntities);
        }

        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    public override async ValueTask<int> SavedChangesAsync(
        SaveChangesCompletedEventData eventData,
        int result,
        CancellationToken cancellationToken = default)
    {
        if (eventData.Context is not null)
        {
            await PublishDomainEventsAsync(eventData.Context);
        }

        return await base.SavedChangesAsync(eventData, result, cancellationToken);
    }

    // On failure nothing is published and the entities keep their events, so a retried
    // SaveChanges on the same context still publishes them.
    public override Task SaveChangesFailedAsync(DbContextErrorEventData eventData, CancellationToken cancellationToken = default)
    {
        if (eventData.Context is not null)
        {
            _deletedEntitiesByContext.Remove(eventData.Context);
        }

        return base.SaveChangesFailedAsync(eventData, cancellationToken);
    }

    private async Task PublishDomainEventsAsync(DbContext context)
    {
        IEnumerable<Entity> trackedEntities = context
            .ChangeTracker
            .Entries<Entity>()
            .Select(entry => entry.Entity);

        if (_deletedEntitiesByContext.TryGetValue(context, out List<Entity>? deletedEntities))
        {
            _deletedEntitiesByContext.Remove(context);

            trackedEntities = trackedEntities.Concat(deletedEntities).Distinct<Entity>(ReferenceEqualityComparer.Instance);
        }

        var domainEvents = trackedEntities
            .SelectMany(entity =>
            {
                IReadOnlyCollection<IDomainEvent> events = entity.DomainEvents;
                entity.ClearDomainEvents();
                return events;
            })
            .ToList();

        if (domainEvents.Count == 0)
        {
            return;
        }

        using IServiceScope scope = serviceScopeFactory.CreateScope();
        IMessageBus bus = scope.ServiceProvider.GetRequiredService<IMessageBus>();

        foreach (IDomainEvent domainEvent in domainEvents)
        {
            // PublishAsync, never InvokeAsync: a domain event may have zero handlers (normal while
            // a feature is being built). InvokeAsync throws IndeterminateRoutesException in that
            // case - after the save already committed - failing a request whose data was stored.
            await bus.PublishAsync(domainEvent);
        }
    }
}
