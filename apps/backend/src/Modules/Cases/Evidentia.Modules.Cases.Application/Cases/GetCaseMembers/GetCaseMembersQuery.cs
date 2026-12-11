using Evidentia.Common.Application.Messaging;

namespace Evidentia.Modules.Cases.Application.Cases.GetCaseMembers;

public sealed record GetCaseMembersQuery(Guid CaseId) : IQuery<CaseMembersResponse>;
