namespace Evidentia.Modules.Analyses.Application.AnalysisRuns.Execution;

// Do the next step of the run: one ai-engine call per message, so no message outlives
// Wolverine's 15-minute handler timeout however many evidences the case has.
public sealed record ContinueAnalysisRun(Guid RunId);
