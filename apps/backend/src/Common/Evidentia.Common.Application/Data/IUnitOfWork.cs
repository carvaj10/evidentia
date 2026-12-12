using System.Data.Common;

namespace Evidentia.Common.Application.Data;

// Shared shape only - never inject it directly in a handler. Each module declares its own
// marker (I{Module}UnitOfWork : IUnitOfWork) implemented by its DbContext; registering this
// interface from more than one module makes DI silently resolve the last module registered.
public interface IUnitOfWork
{
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);

    Task<DbTransaction> BeginTransactionAsync(CancellationToken cancellationToken = default);
}
