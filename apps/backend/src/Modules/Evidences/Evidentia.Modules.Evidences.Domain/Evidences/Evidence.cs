using Evidentia.Common.Domain;

namespace Evidentia.Modules.Evidences.Domain.Evidences;

// A file uploaded to a case (PDF, image, chat export...) and the text the document engine
// extracted from it, page by page. Who may see it is decided by the case (ICaseAccessChecker).
public sealed class Evidence : Entity
{
    public const int FileNameMaxLength = 255;

    // Shared by the upload validator and the upload endpoint's request size limit.
    public const long MaxFileSizeBytes = 50L * 1024 * 1024;

    public const int MaxPerCase = 100;

    private readonly List<EvidencePage> _pages = [];

    private Evidence()
    {
    }

    // The case lives in the Cases module: kept by value, never a foreign key across schemas.
    public Guid CaseId { get; private set; }

    // Identity module user, by value.
    public Guid UploadedBy { get; private set; }

    public EvidenceType Type { get; private set; }

    // The name the user gave the file. Shown to people, never used as a path.
    public string FileName { get; private set; } = string.Empty;

    public string ContentType { get; private set; } = string.Empty;

    public long SizeBytes { get; private set; }

    // Hex, lower case. Proves the file was not changed, and spots the same file uploaded twice.
    public string Sha256 { get; private set; } = string.Empty;

    // Relative to the storage root, built from the ids: cases/{caseId}/evidences/{id}{extension}.
    public string StoragePath { get; private set; } = string.Empty;

    public EvidenceStatus Status { get; private set; }

    // Catalog code of the last failure while Status is Failed.
    public string? FailureCode { get; private set; }

    public IReadOnlyCollection<EvidencePage> Pages => _pages.ToList();

    public static Evidence Create(
        Guid caseId,
        Guid uploadedBy,
        string fileName,
        EvidenceFileFormat format,
        long sizeBytes,
        string sha256)
    {
        ArgumentNullException.ThrowIfNull(format);

        var evidence = new Evidence
        {
            CaseId = caseId,
            UploadedBy = uploadedBy,
            Type = format.Type,
            FileName = CleanFileName(fileName),
            ContentType = format.ContentType,
            SizeBytes = sizeBytes,
            Sha256 = sha256,
            Status = EvidenceStatus.Uploaded,
        };

        evidence.StoragePath = $"cases/{caseId:D}/evidences/{evidence.Id:D}{format.Extension}";
        evidence.Raise(new EvidenceUploadedDomainEvent(evidence.Id, caseId));

        return evidence;
    }

    // The background extraction takes the evidence. A redelivered message finds it already
    // processing and extracts again; a finished one is left alone.
    public Result StartProcessing()
    {
        if (Status is not (EvidenceStatus.Uploaded or EvidenceStatus.Processing))
        {
            return Result.Failure(EvidenceErrors.InvalidStatus(Id, Status));
        }

        Status = EvidenceStatus.Processing;

        return Result.Success();
    }

    public Result MarkProcessed(IReadOnlyCollection<EvidencePage> pages)
    {
        ArgumentNullException.ThrowIfNull(pages);

        if (Status is not EvidenceStatus.Processing)
        {
            return Result.Failure(EvidenceErrors.InvalidStatus(Id, Status));
        }

        _pages.Clear();
        _pages.AddRange(pages);
        Status = EvidenceStatus.Processed;
        FailureCode = null;
        Raise(new EvidenceProcessedDomainEvent(Id, CaseId, _pages.Count));

        return Result.Success();
    }

    public Result MarkFailed(Error reason)
    {
        ArgumentNullException.ThrowIfNull(reason);

        if (Status is not EvidenceStatus.Processing)
        {
            return Result.Failure(EvidenceErrors.InvalidStatus(Id, Status));
        }

        Status = EvidenceStatus.Failed;
        FailureCode = reason.Code;
        Raise(new EvidenceFailedDomainEvent(Id, CaseId, reason.Code));

        return Result.Success();
    }

    // Asked by a person: to retry a failed extraction, or to start one that was not started on
    // upload (Evidences:DocumentEngine:ExtractOnUpload = false).
    public Result RequestExtraction()
    {
        if (Status is not (EvidenceStatus.Uploaded or EvidenceStatus.Failed))
        {
            return Result.Failure(EvidenceErrors.InvalidStatus(Id, Status));
        }

        Status = EvidenceStatus.Uploaded;
        FailureCode = null;

        return Result.Success();
    }

    // Whoever uploaded it, or the case owner. Not while the engine reads it: the extraction would
    // write into a deleted row. The file is removed after the commit (EvidenceDeletedDomainEvent).
    public Result Delete(Guid userId, bool isCaseOwner)
    {
        if (UploadedBy != userId && !isCaseOwner)
        {
            return Result.Failure(EvidenceErrors.CannotDelete);
        }

        if (Status is EvidenceStatus.Processing)
        {
            return Result.Failure(EvidenceErrors.InvalidStatus(Id, Status));
        }

        Raise(new EvidenceDeletedDomainEvent(Id, CaseId, StoragePath));

        return Result.Success();
    }

    // Some browsers send the full client path ("C:\fakepath\invoice.pdf"): keep only the name.
    private static string CleanFileName(string fileName)
    {
        string name = fileName[(fileName.LastIndexOfAny(['/', '\\']) + 1)..];

        return new string([.. name.Where(c => !char.IsControl(c))]).Trim();
    }
}
