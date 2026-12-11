using Evidentia.Common.Application.Messaging;

namespace Evidentia.Modules.Evidences.Application.Evidences.GetEvidenceContent;

public sealed record GetEvidenceContentQuery(Guid CaseId, Guid EvidenceId) : IQuery<EvidenceContentResponse>;
