namespace Evidentia.Modules.Evidences.Application.Evidences.GetEvidenceContent;

// The original file. Whoever receives it disposes Content (Results.File does).
public sealed record EvidenceContentResponse(Stream Content, string ContentType, string FileName);
