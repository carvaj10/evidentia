using Evidentia.Common.Application.Messaging;

namespace Evidentia.Modules.Analyses.Application.AnalysisRuns.RequestCaseAnalysis;

// The "Analyze" button. Returns the id of the run, which goes on in the background.
public sealed record RequestCaseAnalysisCommand(Guid CaseId) : ICommand<Guid>;
