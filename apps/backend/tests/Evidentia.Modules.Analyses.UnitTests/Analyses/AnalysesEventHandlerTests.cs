using Evidentia.Common.Application.Messaging;
using Evidentia.Common.Application.Realtime;
using Evidentia.Modules.Analyses.Application.Abstractions.Data;
using Evidentia.Modules.Analyses.Application.Analyses.MarkStale;
using Evidentia.Modules.Analyses.Application.Analyses.RemoveEvidence;
using Evidentia.Modules.Analyses.Application.AnalysisRuns.Execution;
using Evidentia.Modules.Analyses.Application.AnalysisRuns.RequestCaseAnalysis;
using Evidentia.Modules.Analyses.Domain.Analyses;
using Evidentia.Modules.Analyses.Domain.AnalysisRuns;
using Evidentia.Modules.Cases.PublicApi.IntegrationEvents;
using Evidentia.Modules.Evidences.PublicApi.IntegrationEvents;

namespace Evidentia.Modules.Analyses.UnitTests.Analyses;

public sealed class AnalysesEventHandlerTests
{
    private readonly ICaseEventPublisher _publisher = Substitute.For<ICaseEventPublisher>();
    private readonly Guid _caseId = Guid.NewGuid();
    private readonly Guid _runId = Guid.NewGuid();

    [Fact]
    public async Task Requested_Should_QueueTheFirstStep()
    {
        // Arrange
        IMessageScheduler scheduler = Substitute.For<IMessageScheduler>();

        // Act
        await new AnalysisRunRequestedDomainEventHandler(scheduler)
            .Handle(new AnalysisRunRequestedDomainEvent(_runId, _caseId), CancellationToken.None);

        // Assert
        await scheduler.Received(1).EnqueueAsync(Arg.Is<ContinueAnalysisRun>(m => m.RunId == _runId), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Progressed_Should_NotifyAgentProgress()
    {
        // Act
        await new AnalysisRunProgressedDomainEventHandler(_publisher)
            .Handle(new AnalysisRunProgressedDomainEvent(_runId, _caseId, AnalysisRunStep.Documents, 1, 2), CancellationToken.None);

        // Assert
        await _publisher.Received(1).PublishAsync(_caseId, CaseEventTypes.AgentProgress, Arg.Any<object?>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Completed_Should_NotifyAnalysisCompleted()
    {
        // Act
        await new AnalysisRunCompletedDomainEventHandler(_publisher)
            .Handle(new AnalysisRunCompletedDomainEvent(_runId, _caseId), CancellationToken.None);

        // Assert
        await _publisher.Received(1).PublishAsync(_caseId, CaseEventTypes.AnalysisCompleted, Arg.Any<object?>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Failed_Should_NotifyAnalysisFailed()
    {
        // Act
        await new AnalysisRunFailedDomainEventHandler(_publisher)
            .Handle(new AnalysisRunFailedDomainEvent(_runId, _caseId, AnalysisRunErrors.Rejected.Code), CancellationToken.None);

        // Assert
        await _publisher.Received(1).PublishAsync(_caseId, CaseEventTypes.AnalysisFailed, Arg.Any<object?>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task EvidenceAnalyzed_Should_NotifyEvidenceAnalyzed()
    {
        // Act
        await new EvidenceAnalyzedDomainEventHandler(_publisher)
            .Handle(new EvidenceAnalyzedDomainEvent(Guid.NewGuid(), _caseId, Guid.NewGuid()), CancellationToken.None);

        // Assert
        await _publisher.Received(1).PublishAsync(_caseId, CaseEventTypes.EvidenceAnalyzed, Arg.Any<object?>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task EvidenceProcessed_Should_MarkTheCurrentCaseAnalysesStale()
    {
        // Arrange
        IAnalysisRepository repository = Substitute.For<IAnalysisRepository>();
        IAnalysesUnitOfWork unitOfWork = Substitute.For<IAnalysesUnitOfWork>();
        Guid evidenceId = Guid.NewGuid();
        VerifiedReport verified = CitationVerifier.Verify(
            TestData.Report(AnalysisAgent.Investigator, evidenceId),
            new CitationSources(null, [new CitedPage(evidenceId, 1, TestData.PageText)]));
        var analysis = Analysis.ForCase(_caseId, _runId, verified);
        repository.GetCurrentCaseAnalysesAsync(_caseId, Arg.Any<CancellationToken>()).Returns([analysis]);

        // Act
        await new EvidenceProcessedIntegrationEventHandler(repository, unitOfWork)
            .Handle(new EvidenceProcessedIntegrationEvent(Guid.NewGuid(), DateTime.UtcNow, _caseId, Guid.NewGuid()), CancellationToken.None);

        // Assert
        analysis.Stale.ShouldBeTrue();
        await unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CaseDescriptionChanged_Should_MarkTheCurrentCaseAnalysesStale()
    {
        // Arrange
        IAnalysisRepository repository = Substitute.For<IAnalysisRepository>();
        IAnalysesUnitOfWork unitOfWork = Substitute.For<IAnalysesUnitOfWork>();
        Analysis analysis = CaseAnalysis();
        repository.GetCurrentCaseAnalysesAsync(_caseId, Arg.Any<CancellationToken>()).Returns([analysis]);

        // Act
        await new CaseDescriptionChangedIntegrationEventHandler(repository, unitOfWork)
            .Handle(new CaseDescriptionChangedIntegrationEvent(Guid.NewGuid(), DateTime.UtcNow, _caseId), CancellationToken.None);

        // Assert
        analysis.Stale.ShouldBeTrue();
        await unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task EvidenceDeleted_Should_RemoveItsAnalysis_AndMarkTheCaseAnalysesStale()
    {
        // Arrange
        IAnalysisRepository repository = Substitute.For<IAnalysisRepository>();
        IAnalysesUnitOfWork unitOfWork = Substitute.For<IAnalysesUnitOfWork>();
        Guid evidenceId = Guid.NewGuid();
        var documentAnalysis = Analysis.ForDocument(_caseId, _runId, evidenceId, Verified(evidenceId));
        Analysis caseAnalysis = CaseAnalysis();
        repository.GetDocumentAnalysisAsync(evidenceId, Arg.Any<CancellationToken>()).Returns(documentAnalysis);
        repository.GetCurrentCaseAnalysesAsync(_caseId, Arg.Any<CancellationToken>()).Returns([caseAnalysis]);

        // Act
        await new EvidenceDeletedIntegrationEventHandler(repository, unitOfWork)
            .Handle(new EvidenceDeletedIntegrationEvent(Guid.NewGuid(), DateTime.UtcNow, _caseId, evidenceId), CancellationToken.None);

        // Assert
        repository.Received(1).Remove(documentAnalysis);
        caseAnalysis.Stale.ShouldBeTrue();
        await unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task EvidenceDeleted_Should_DoNothingMore_WhenTheEvidenceHadNoAnalysis()
    {
        // Arrange
        IAnalysisRepository repository = Substitute.For<IAnalysisRepository>();
        IAnalysesUnitOfWork unitOfWork = Substitute.For<IAnalysesUnitOfWork>();
        repository.GetDocumentAnalysisAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns((Analysis?)null);
        repository.GetCurrentCaseAnalysesAsync(_caseId, Arg.Any<CancellationToken>()).Returns([]);

        // Act
        await new EvidenceDeletedIntegrationEventHandler(repository, unitOfWork)
            .Handle(new EvidenceDeletedIntegrationEvent(Guid.NewGuid(), DateTime.UtcNow, _caseId, Guid.NewGuid()), CancellationToken.None);

        // Assert
        repository.DidNotReceive().Remove(Arg.Any<Analysis>());
    }

    private static VerifiedReport Verified(Guid evidenceId) =>
        CitationVerifier.Verify(
            TestData.Report(AnalysisAgent.Investigator, evidenceId),
            new CitationSources(null, [new CitedPage(evidenceId, 1, TestData.PageText)]));

    private Analysis CaseAnalysis() => Analysis.ForCase(_caseId, _runId, Verified(Guid.NewGuid()));
}
