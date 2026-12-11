namespace Evidentia.Modules.Analyses.Domain.Analyses;

// The ai-engine agent that wrote the analysis (analysis.schema.json "agent").
public enum AnalysisAgent
{
    Investigator,
    Verifier,
    Contractual,
    Negotiator,
    Reporter,
    Auditor,
}
