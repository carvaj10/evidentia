using Evidentia.Common.Application.Messaging;

namespace Evidentia.Modules.Cases.Application.Cases.GetCase;

public sealed record GetCaseQuery(Guid CaseId) : IQuery<CaseResponse>;
