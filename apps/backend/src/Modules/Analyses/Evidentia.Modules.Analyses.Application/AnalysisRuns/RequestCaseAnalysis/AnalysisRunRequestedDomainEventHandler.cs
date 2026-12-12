using Evidentia.Common.Application.Messaging;
using Evidentia.Modules.Analyses.Application.AnalysisRuns.Execution;
using Evidentia.Modules.Analyses.Domain.AnalysisRuns;

namespace Evidentia.Modules.Analyses.Application.AnalysisRuns.RequestCaseAnalysis;

public sealed class AnalysisRunRequestedDomainEventHandler(IMessageScheduler messageScheduler)
    : IDomainEventHandler<AnalysisRunRequestedDomainEvent>
{
    public Task Handle(AnalysisRunRequestedDomainEvent domainEvent, CancellationToken cancellationToken) =>
        messageScheduler.EnqueueAsync(new ContinueAnalysisRun(domainEvent.RunId), cancellationToken);
}
