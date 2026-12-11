using Evidentia.Common.Application.Messaging;

namespace Evidentia.Modules.Evidences.Application.Evidences.GetEvidence;

public sealed record GetEvidenceQuery(Guid CaseId, Guid EvidenceId) : IQuery<EvidenceResponse>;
