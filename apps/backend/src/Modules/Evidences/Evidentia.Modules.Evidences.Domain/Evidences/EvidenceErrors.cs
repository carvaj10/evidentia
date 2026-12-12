using Evidentia.Common.Domain;

namespace Evidentia.Modules.Evidences.Domain.Evidences;

public static class EvidenceErrors
{
    // Same code as CaseErrors.NotFound, which is in the catalog (CaseErrorCatalog): a case the
    // user can't see answers exactly as in the Cases module, and never reveals that it exists.
    public static Error CaseNotFound(Guid caseId) => Error.NotFound("Cases.NotFound", new { caseId });

    public static Error NotFound(Guid evidenceId) => Error.NotFound("Evidences.NotFound", new { evidenceId });

    public static Error Duplicate(string fileName) => Error.Conflict("Evidences.Duplicate", new { fileName });

    public static Error LimitReached(int max) => Error.Problem("Evidences.LimitReached", new { max });

    public static readonly Error ContentMismatch = Error.Problem("Evidences.ContentMismatch");

    public static Error InvalidStatus(Guid evidenceId, EvidenceStatus status) =>
        Error.Conflict("Evidences.InvalidStatus", new { evidenceId, status });

    // The document engine could not read the file (corrupt, encrypted...): retrying won't help.
    public static readonly Error ExtractionFailed = Error.Problem("Evidences.ExtractionFailed");

    // The document engine did not answer, or answered wrongly, even after retrying.
    public static readonly Error DocumentEngineUnavailable = Error.Failure("Evidences.DocumentEngineUnavailable");

    // Only whoever uploaded the evidence, or the case owner, deletes it.
    public static readonly Error CannotDelete = Error.Forbidden("Evidences.CannotDelete");

    // An analysis run of the case is reading the evidences.
    public static readonly Error AnalysisInProgress = Error.Conflict("Evidences.AnalysisInProgress");

    // The row exists but the file is gone from storage.
    public static Error FileMissing(Guid evidenceId) => Error.Failure("Evidences.FileMissing", new { evidenceId });
}
