using Evidentia.Common.Application.Messaging;

namespace Evidentia.Modules.Analyses.Application.Analyses.GetCaseAnalyses;

public sealed record GetCaseAnalysesQuery(Guid CaseId) : IQuery<CaseAnalysesResponse>;
