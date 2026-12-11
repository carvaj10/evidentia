namespace Evidentia.Modules.Analyses.Domain.Analyses;

// A page of an evidence, exactly as it was sent to the ai-engine.
public sealed record CitedPage(Guid EvidenceId, int Number, string Text);
