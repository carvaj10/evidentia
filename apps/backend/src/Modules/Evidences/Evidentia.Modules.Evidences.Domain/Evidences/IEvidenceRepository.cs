namespace Evidentia.Modules.Evidences.Domain.Evidences;

public interface IEvidenceRepository
{
    // Loads the evidence with its pages.
    Task<Evidence?> GetAsync(Guid evidenceId, CancellationToken cancellationToken = default);

    Task<int> CountInCaseAsync(Guid caseId, CancellationToken cancellationToken = default);

    // The file name of the case's evidence with that content, if one was already uploaded.
    Task<string?> GetFileNameByHashAsync(Guid caseId, string sha256, CancellationToken cancellationToken = default);

    void Insert(Evidence evidence);

    // Its pages go with it.
    void Remove(Evidence evidence);
}
