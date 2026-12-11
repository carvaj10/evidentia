using System.Security.Cryptography;
using Evidentia.Common.Application.Authentication;
using Evidentia.Common.Application.Messaging;
using Evidentia.Common.Application.Storage;
using Evidentia.Common.Domain;
using Evidentia.Modules.Evidences.Application.Abstractions.Data;
using Evidentia.Modules.Evidences.Domain.Evidences;

namespace Evidentia.Modules.Evidences.Application.Evidences.UploadEvidence;

// Anyone who can see the case (owner or invited) can add evidence to it. The file is stored
// first and the row saved after: the extraction starts from the EvidenceUploadedDomainEvent.
public sealed class UploadEvidenceCommandHandler(
    ICaseAccessChecker caseAccessChecker,
    ICurrentUser currentUser,
    IEvidenceRepository evidenceRepository,
    IEvidencesUnitOfWork unitOfWork,
    IFileStorage fileStorage)
    : ICommandHandler<UploadEvidenceCommand, Guid>
{
    public async Task<Result<Guid>> Handle(UploadEvidenceCommand command, CancellationToken cancellationToken)
    {
        if (!await caseAccessChecker.CanAccessAsync(command.CaseId, currentUser.UserId, currentUser.Email, cancellationToken))
        {
            return Result.Failure<Guid>(EvidenceErrors.CaseNotFound(command.CaseId));
        }

        if (await evidenceRepository.CountInCaseAsync(command.CaseId, cancellationToken) >= Evidence.MaxPerCase)
        {
            return Result.Failure<Guid>(EvidenceErrors.LimitReached(Evidence.MaxPerCase));
        }

        // The validator only lets supported extensions through.
        EvidenceFileFormat format = EvidenceFileFormat.FromFileName(command.FileName)
            ?? throw new InvalidOperationException("The file extension was not validated before the handler.");

        if (!command.Content.CanSeek)
        {
            throw new InvalidOperationException("The uploaded content must be seekable.");
        }

        if (!await HasSignatureOfAsync(format, command.Content, cancellationToken))
        {
            return Result.Failure<Guid>(EvidenceErrors.ContentMismatch);
        }

        string sha256 = await HashAsync(command.Content, cancellationToken);
        string? existingFileName = await evidenceRepository.GetFileNameByHashAsync(command.CaseId, sha256, cancellationToken);

        if (existingFileName is not null)
        {
            return Result.Failure<Guid>(EvidenceErrors.Duplicate(existingFileName));
        }

        var evidence = Evidence.Create(command.CaseId, currentUser.UserId, command.FileName, format, command.SizeBytes, sha256);

        command.Content.Position = 0;
        await fileStorage.SaveAsync(evidence.StoragePath, command.Content, cancellationToken);

        evidenceRepository.Insert(evidence);

        try
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }
        catch
        {
            // Without its row nobody can reach the file: don't leave it behind.
            await fileStorage.DeleteAsync(evidence.StoragePath, CancellationToken.None);
            throw;
        }

        return evidence.Id;
    }

    private static async Task<bool> HasSignatureOfAsync(EvidenceFileFormat format, Stream content, CancellationToken cancellationToken)
    {
        byte[] header = new byte[EvidenceFileFormat.HeaderLength];
        content.Position = 0;
        int read = await content.ReadAtLeastAsync(header, header.Length, throwOnEndOfStream: false, cancellationToken);

        return format.Matches(header.AsSpan(0, read));
    }

    private static async Task<string> HashAsync(Stream content, CancellationToken cancellationToken)
    {
        content.Position = 0;
        byte[] hash = await SHA256.HashDataAsync(content, cancellationToken);

        return Convert.ToHexStringLower(hash);
    }
}
