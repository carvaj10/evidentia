namespace Evidentia.Common.Application.Storage;

// Uploaded evidence files and generated reports. Paths are relative to the storage root
// (Storage:RootPath) and always use '/': e.g. "cases/{caseId}/evidences/{evidenceId}.pdf".
public interface IFileStorage
{
    Task SaveAsync(string relativePath, Stream content, CancellationToken cancellationToken = default);

    Task<Stream?> OpenReadAsync(string relativePath, CancellationToken cancellationToken = default);

    Task<bool> ExistsAsync(string relativePath, CancellationToken cancellationToken = default);

    Task DeleteAsync(string relativePath, CancellationToken cancellationToken = default);
}
