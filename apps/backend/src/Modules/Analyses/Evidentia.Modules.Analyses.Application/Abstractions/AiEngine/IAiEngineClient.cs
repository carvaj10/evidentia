using Evidentia.Common.Domain;
using Evidentia.Modules.Analyses.Domain.Analyses;
using Evidentia.Modules.Cases.PublicApi;
using Evidentia.Modules.Evidences.PublicApi;

namespace Evidentia.Modules.Analyses.Application.Abstractions.AiEngine;

// The ai-engine (analysis-request.schema.json, proposed in docs/cambios-fuera-del-backend).
// Failures come back as AnalysisRunErrors.Rejected (the engine refused the input: retrying won't
// help) or AnalysisRunErrors.AiEngineUnavailable (after the client's own retries). The reports
// still carry unchecked citations: CitationVerifier comes next.
public interface IAiEngineClient
{
    // POST /agents/investigator/run, scope document: one evidence.
    Task<Result<AgentReport>> AnalyzeDocumentAsync(
        CaseSnapshot @case,
        ProcessedEvidence evidence,
        CancellationToken cancellationToken = default);

    // POST /workflows/case-analysis, scope case: every processed evidence. One report per agent.
    Task<Result<IReadOnlyList<AgentReport>>> AnalyzeCaseAsync(
        CaseSnapshot @case,
        IReadOnlyList<ProcessedEvidence> evidences,
        CancellationToken cancellationToken = default);
}
