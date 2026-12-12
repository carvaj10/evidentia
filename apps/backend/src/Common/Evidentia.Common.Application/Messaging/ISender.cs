using Evidentia.Common.Domain;

namespace Evidentia.Common.Application.Messaging;

// Single entry point for commands and queries. The implementation (Common.Infrastructure
// Messaging.Sender) validates, logs and invokes the handler through Wolverine.
public interface ISender
{
    Task<Result> Send(ICommand command, CancellationToken cancellationToken = default);

    Task<Result<TResponse>> Send<TResponse>(ICommand<TResponse> command, CancellationToken cancellationToken = default);

    Task<Result<TResponse>> Send<TResponse>(IQuery<TResponse> query, CancellationToken cancellationToken = default);
}
