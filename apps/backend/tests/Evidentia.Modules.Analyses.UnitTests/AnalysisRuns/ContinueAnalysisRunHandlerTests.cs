using Evidentia.Common.Application.Messaging;
using Evidentia.Common.Domain;
using Evidentia.Modules.Analyses.Application.Abstractions.AiEngine;
using Evidentia.Modules.Analyses.Application.Abstractions.Data;
using Evidentia.Modules.Analyses.Application.AnalysisRuns.Execution;
using Evidentia.Modules.Analyses.Domain.Analyses;
using Evidentia.Modules.Analyses.Domain.AnalysisRuns;
using Evidentia.Modules.Cases.PublicApi;
using Evidentia.Modules.Evidences.PublicApi;
using Microsoft.Extensions.Logging.Abstractions;

namespace Evidentia.Modules.Analyses.UnitTests.AnalysisRuns;

public sealed class ContinueAnalysisRunHandlerTests
{
    private readonly IAnalysisRunRepository _runRepository = Substitute.For<IAnalysisRunRepository>();
    private readonly IAnalysisRepository _analysisRepository = Substitute.For<IAnalysisRepository>();
    private readonly IAnalysesUnitOfWork _unitOfWork = Substitute.For<IAnalysesUnitOfWork>();
    private readonly ICasesApi _casesApi = Substitute.For<ICasesApi>();
    private readonly IEvidencesApi _evidencesApi = Substitute.For<IEvidencesApi>();
    private readonly IAiEngineClient _aiEngine = Substitute.For<IAiEngineClient>();
    private readonly IMessageScheduler _messageScheduler = Substitute.For<IMessageScheduler>();
    private readonly ContinueAnalysisRunHandler _handler;
    private readonly Guid _caseId = Guid.NewGuid();
    private readonly AnalysisRun _run;
    private readonly CaseSnapshot _case;
    private readonly ProcessedEvidence _first;
    private readonly ProcessedEvidence _second;

    public ContinueAnalysisRunHandlerTests()
    {
        _run = AnalysisRun.Request(_caseId, Guid.NewGuid());
        _case = TestData.Case(_caseId);
        _first = TestData.Evidence(_caseId);
        _second = TestData.Evidence(_caseId);

        _runRepository.GetAsync(_run.Id, Arg.Any<CancellationToken>()).Returns(_run);
        _casesApi.GetAsync(_caseId, Arg.Any<CancellationToken>()).Returns(_case);
        _evidencesApi.GetProcessedAsync(_caseId, Arg.Any<CancellationToken>()).Returns([_first, _second]);
        _analysisRepository.GetAnalyzedEvidenceIdsAsync(_caseId, Arg.Any<CancellationToken>()).Returns([]);

        _handler = new ContinueAnalysisRunHandler(
            _runRepository,
            _analysisRepository,
            _unitOfWork,
            _casesApi,
            _evidencesApi,
            _aiEngine,
            _messageScheduler,
            NullLogger<ContinueAnalysisRunHandler>.Instance);
    }

    [Fact]
    public async Task Handle_Should_AnalyzeTheFirstPendingDocument_AndQueueTheNextStep()
    {
        // Arrange
        _aiEngine.AnalyzeDocumentAsync(_case, _first, Arg.Any<CancellationToken>())
            .Returns(TestData.Report(AnalysisAgent.Investigator, _first.Id));

        // Act
        await _handler.Handle(new ContinueAnalysisRun(_run.Id), CancellationToken.None);

        // Assert
        _analysisRepository.Received(1).Insert(Arg.Is<Analysis>(a =>
            a.Scope == AnalysisScope.Document
            && a.EvidenceId == _first.Id
            && a.RunId == _run.Id
            && a.Findings.Count == 1
            && a.Findings[0].Title == "Warranty"));
        _run.Status.ShouldBe(AnalysisRunStatus.Running);
        _run.DocumentsAnalyzed.ShouldBe(1);
        _run.DocumentsTotal.ShouldBe(2);
        await _messageScheduler.Received(1).EnqueueAsync(
            Arg.Is<ContinueAnalysisRun>(m => m.RunId == _run.Id), Arg.Any<CancellationToken>());
        await _aiEngine.DidNotReceive().AnalyzeCaseAsync(
            Arg.Any<CaseSnapshot>(), Arg.Any<IReadOnlyList<ProcessedEvidence>>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_Should_SkipTheDocumentsAlreadyAnalyzed()
    {
        // Arrange
        _analysisRepository.GetAnalyzedEvidenceIdsAsync(_caseId, Arg.Any<CancellationToken>()).Returns([_first.Id]);
        _aiEngine.AnalyzeDocumentAsync(_case, _second, Arg.Any<CancellationToken>())
            .Returns(TestData.Report(AnalysisAgent.Investigator, _second.Id));

        // Act
        await _handler.Handle(new ContinueAnalysisRun(_run.Id), CancellationToken.None);

        // Assert
        await _aiEngine.DidNotReceive().AnalyzeDocumentAsync(_case, _first, Arg.Any<CancellationToken>());
        _analysisRepository.Received(1).Insert(Arg.Is<Analysis>(a => a.EvidenceId == _second.Id));
        _run.DocumentsAnalyzed.ShouldBe(2);
    }

    [Fact]
    public async Task Handle_Should_AnalyzeTheCase_AndComplete_WhenEveryDocumentIsAnalyzed()
    {
        // Arrange
        _analysisRepository.GetAnalyzedEvidenceIdsAsync(_caseId, Arg.Any<CancellationToken>()).Returns([_first.Id, _second.Id]);
        _aiEngine.AnalyzeCaseAsync(_case, Arg.Any<IReadOnlyList<ProcessedEvidence>>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success<IReadOnlyList<AgentReport>>(
            [
                TestData.Report(AnalysisAgent.Investigator, _first.Id),
                TestData.Report(AnalysisAgent.Contractual, _second.Id),
                TestData.Report(AnalysisAgent.Contractual, _second.Id),
            ]));

        // Act
        await _handler.Handle(new ContinueAnalysisRun(_run.Id), CancellationToken.None);

        // Assert
        _analysisRepository.Received(1).Insert(Arg.Is<Analysis>(a => a.Scope == AnalysisScope.Case && a.Agent == AnalysisAgent.Investigator));
        _analysisRepository.Received(1).Insert(Arg.Is<Analysis>(a => a.Scope == AnalysisScope.Case && a.Agent == AnalysisAgent.Contractual));
        _run.Status.ShouldBe(AnalysisRunStatus.Completed);
        _run.Step.ShouldBe(AnalysisRunStep.Case);
        await _messageScheduler.DidNotReceive().EnqueueAsync(Arg.Any<ContinueAnalysisRun>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_Should_FailTheRun_WhenTheEngineFails()
    {
        // Arrange
        _aiEngine.AnalyzeDocumentAsync(_case, _first, Arg.Any<CancellationToken>())
            .Returns(Result.Failure<AgentReport>(AnalysisRunErrors.AiEngineUnavailable));

        // Act
        await _handler.Handle(new ContinueAnalysisRun(_run.Id), CancellationToken.None);

        // Assert
        _run.Status.ShouldBe(AnalysisRunStatus.Failed);
        _run.FailureCode.ShouldBe(AnalysisRunErrors.AiEngineUnavailable.Code);
        _analysisRepository.DidNotReceive().Insert(Arg.Any<Analysis>());
        await _messageScheduler.DidNotReceive().EnqueueAsync(Arg.Any<ContinueAnalysisRun>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_Should_FailTheRun_WhenNoEvidenceIsProcessedAnymore()
    {
        // Arrange
        _evidencesApi.GetProcessedAsync(_caseId, Arg.Any<CancellationToken>()).Returns([]);

        // Act
        await _handler.Handle(new ContinueAnalysisRun(_run.Id), CancellationToken.None);

        // Assert
        _run.Status.ShouldBe(AnalysisRunStatus.Failed);
        _run.FailureCode.ShouldBe(AnalysisRunErrors.NoProcessedEvidence.Code);
        await _aiEngine.DidNotReceive().AnalyzeDocumentAsync(
            Arg.Any<CaseSnapshot>(), Arg.Any<ProcessedEvidence>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_Should_DoNothing_WhenTheRunAlreadyFinished()
    {
        // Arrange
        _run.Start();
        _run.Fail(AnalysisRunErrors.Abandoned);

        // Act
        await _handler.Handle(new ContinueAnalysisRun(_run.Id), CancellationToken.None);

        // Assert
        await _casesApi.DidNotReceive().GetAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_Should_DoNothing_WhenTheRunDoesNotExist()
    {
        // Act
        await _handler.Handle(new ContinueAnalysisRun(Guid.NewGuid()), CancellationToken.None);

        // Assert
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
