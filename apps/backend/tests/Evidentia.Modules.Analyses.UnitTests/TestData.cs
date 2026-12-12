using Evidentia.Modules.Analyses.Domain.Analyses;
using Evidentia.Modules.Cases.PublicApi;
using Evidentia.Modules.Evidences.PublicApi;

namespace Evidentia.Modules.Analyses.UnitTests;

internal static class TestData
{
    public const string PageText = "The warranty covers the engine for two years.";

    public static CaseSnapshot Case(Guid caseId, string? description = "The engine broke after a month.") =>
        new(caseId, Guid.NewGuid(), "Motorbike dispute", description, "collecting", DateTime.UtcNow, DateTime.UtcNow);

    public static ProcessedEvidence Evidence(Guid caseId, Guid? evidenceId = null) =>
        new(evidenceId ?? Guid.NewGuid(), caseId, "pdf", "invoice.pdf", new string('a', 64), [new EvidencePageText(1, PageText)]);

    // One finding cited on page 1 of the evidence (kept by CitationVerifier) and one cited with a
    // quote that is nowhere (dropped).
    public static AgentReport Report(AnalysisAgent agent, Guid evidenceId) =>
        new(
            agent,
            "Summary",
            0.7,
            [
                new Finding("Warranty", null, Severity.High, [new Citation(CitationSource.Evidence, evidenceId, 1, "covers the engine")]),
                new Finding("Invented", null, Severity.Low, [new Citation(CitationSource.Evidence, evidenceId, 1, "never written anywhere")]),
            ],
            [],
            [],
            []);
}
