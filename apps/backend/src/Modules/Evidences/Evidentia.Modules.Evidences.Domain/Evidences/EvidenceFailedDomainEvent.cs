using Evidentia.Common.Domain;

namespace Evidentia.Modules.Evidences.Domain.Evidences;

// ErrorCode is the catalog code of the reason (Evidences.ExtractionFailed, ...).
public sealed class EvidenceFailedDomainEvent(Guid evidenceId, Guid caseId, string errorCode) : DomainEvent
{
    public Guid EvidenceId { get; init; } = evidenceId;

    public Guid CaseId { get; init; } = caseId;

    public string ErrorCode { get; init; } = errorCode;
}
