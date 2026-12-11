using Evidentia.Common.Application.Messaging;

namespace Evidentia.Modules.Evidences.Application.Evidences.UploadEvidence;

// Content must be seekable: the handler reads it three times (signature, hash, storage). The
// endpoint passes ASP.NET Core's buffered form file, which is.
public sealed record UploadEvidenceCommand(Guid CaseId, string FileName, long SizeBytes, Stream Content) : ICommand<Guid>;
