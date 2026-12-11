namespace Evidentia.Common.Application.Messaging;

public interface IBaseQuery;

#pragma warning disable S2326 // TResponse is a phantom type consumed by IQueryHandler<TQuery, TResponse>
public interface IQuery<TResponse> : IBaseQuery;
#pragma warning restore S2326
