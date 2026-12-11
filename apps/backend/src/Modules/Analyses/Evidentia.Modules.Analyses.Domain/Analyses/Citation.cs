namespace Evidentia.Modules.Analyses.Domain.Analyses;

// Where a statement comes from. EvidenceId and Page are set when Source is Evidence. Quote is
// the cited fragment as the engine copied it: CitationVerifier keeps the citation only if the
// fragment is in that text.
public sealed record Citation(CitationSource Source, Guid? EvidenceId, int? Page, string Quote);
