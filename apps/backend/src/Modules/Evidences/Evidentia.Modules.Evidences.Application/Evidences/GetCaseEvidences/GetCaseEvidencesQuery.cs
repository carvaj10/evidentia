using Evidentia.Common.Application.Messaging;

namespace Evidentia.Modules.Evidences.Application.Evidences.GetCaseEvidences;

// Not paged: a case holds at most Evidence.MaxPerCase evidences.
public sealed record GetCaseEvidencesQuery(Guid CaseId) : IQuery<IReadOnlyList<EvidenceSummaryResponse>>;
