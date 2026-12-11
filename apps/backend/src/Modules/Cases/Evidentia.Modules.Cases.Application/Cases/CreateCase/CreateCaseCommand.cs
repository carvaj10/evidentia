using Evidentia.Common.Application.Messaging;

namespace Evidentia.Modules.Cases.Application.Cases.CreateCase;

// The owner is the signed-in user (ICurrentUser), never a field of the request.
public sealed record CreateCaseCommand(string Title, string? Description) : ICommand<Guid>;
