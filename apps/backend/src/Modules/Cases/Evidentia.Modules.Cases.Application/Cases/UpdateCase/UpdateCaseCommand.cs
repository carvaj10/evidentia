using Evidentia.Common.Application.Messaging;

namespace Evidentia.Modules.Cases.Application.Cases.UpdateCase;

// Replaces the title and the description (null or blank removes it).
public sealed record UpdateCaseCommand(Guid CaseId, string Title, string? Description) : ICommand;
