namespace Evidentia.Common.Application.Messaging;

public interface ICommand : IBaseCommand;

#pragma warning disable S2326 // TResponse is a phantom type consumed by ICommandHandler<TCommand, TResponse>
public interface ICommand<TResponse> : IBaseCommand;
#pragma warning restore S2326

public interface IBaseCommand;
