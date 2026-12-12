using Evidentia.Common.Application.Messaging;

namespace Evidentia.Modules.Evidences.Application.Evidences.DeleteEvidence;

public sealed record DeleteEvidenceCommand(Guid CaseId, Guid EvidenceId) : ICommand;
