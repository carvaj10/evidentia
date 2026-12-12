using Evidentia.Common.Application.Authentication;
using Evidentia.Common.Application.Clock;
using Evidentia.Common.Domain;
using Evidentia.Modules.Analyses.Application.Abstractions.Data;
using Evidentia.Modules.Analyses.Application.AnalysisRuns.RequestCaseAnalysis;
using Evidentia.Modules.Analyses.Domain.AnalysisRuns;
using Evidentia.Modules.Evidences.PublicApi;

namespace Evidentia.Modules.Analyses.UnitTests.AnalysisRuns;

public sealed class RequestCaseAnalysisCommandHandlerTests
{
    private static readonly DateTime Now = new(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc);

    private readonly ICaseAccessChecker _caseAccessChecker = Substitute.For<ICaseAccessChecker>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IEvidencesApi _evidencesApi = Substitute.For<IEvidencesApi>();
    private readonly IAnalysisRunRepository _runRepository = Substitute.For<IAnalysisRunRepository>();
    private readonly IAnalysesUnitOfWork _unitOfWork = Substitute.For<IAnalysesUnitOfWork>();
    private readonly IDateTimeProvider _clock = Substitute.For<IDateTimeProvider>();
    private readonly RequestCaseAnalysisCommandHandler _handler;
    private readonly Guid _caseId = Guid.NewGuid();
    private readonly Guid _userId = Guid.NewGuid();

    public RequestCaseAnalysisCommandHandlerTests()
    {
        _currentUser.UserId.Returns(_userId);
        _currentUser.Email.Returns("client@example.com");
        _caseAccessChecker.CanAccessAsync(_caseId, _userId, "client@example.com", Arg.Any<CancellationToken>()).Returns(true);
        _evidencesApi.CountProcessedAsync(_caseId, Arg.Any<CancellationToken>()).Returns(2);
        _runRepository.GetActiveAsync(_caseId, Arg.Any<CancellationToken>()).Returns((AnalysisRun?)null);
        _clock.UtcNow.Returns(Now);

        _handler = new RequestCaseAnalysisCommandHandler(
            _caseAccessChecker,
            _currentUser,
            _evidencesApi,
            _runRepository,
            _unitOfWork,
            _clock);
    }

    [Fact]
    public async Task Handle_Should_QueueARun()
    {
        // Act
        Result<Guid> result = await _handler.Handle(new RequestCaseAnalysisCommand(_caseId), CancellationToken.None);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        _runRepository.Received(1).Insert(Arg.Is<AnalysisRun>(r =>
            r.Id == result.Value && r.CaseId == _caseId && r.RequestedBy == _userId && r.Status == AnalysisRunStatus.Queued));
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_Should_ReturnNotFound_WhenTheUserCannotSeeTheCase()
    {
        // Arrange
        _caseAccessChecker.CanAccessAsync(_caseId, _userId, Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(false);

        // Act
        Result<Guid> result = await _handler.Handle(new RequestCaseAnalysisCommand(_caseId), CancellationToken.None);

        // Assert
        result.Error.ShouldBe(AnalysisRunErrors.CaseNotFound(_caseId));
        _runRepository.DidNotReceive().Insert(Arg.Any<AnalysisRun>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_Should_ReturnNoProcessedEvidence_WhenNothingCanBeAnalyzed()
    {
        // Arrange
        _evidencesApi.CountProcessedAsync(_caseId, Arg.Any<CancellationToken>()).Returns(0);

        // Act
        Result<Guid> result = await _handler.Handle(new RequestCaseAnalysisCommand(_caseId), CancellationToken.None);

        // Assert
        result.Error.ShouldBe(AnalysisRunErrors.NoProcessedEvidence);
        _runRepository.DidNotReceive().Insert(Arg.Any<AnalysisRun>());
    }

    [Fact]
    public async Task Handle_Should_ReturnAlreadyRunning_WhenAnotherRunMoves()
    {
        // Arrange
        var active = AnalysisRun.Request(_caseId, Guid.NewGuid());
        active.SetUpdatedAt(Now.AddMinutes(-5));
        _runRepository.GetActiveAsync(_caseId, Arg.Any<CancellationToken>()).Returns(active);

        // Act
        Result<Guid> result = await _handler.Handle(new RequestCaseAnalysisCommand(_caseId), CancellationToken.None);

        // Assert
        result.Error.ShouldBe(AnalysisRunErrors.AlreadyRunning(_caseId));
        active.Status.ShouldBe(AnalysisRunStatus.Queued);
        _runRepository.DidNotReceive().Insert(Arg.Any<AnalysisRun>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_Should_AbandonAStillRun_AndQueueANewOne()
    {
        // Arrange
        var stuck = AnalysisRun.Request(_caseId, Guid.NewGuid());
        stuck.Start();
        stuck.SetUpdatedAt(Now - AnalysisRun.AbandonedAfter - TimeSpan.FromMinutes(1));
        _runRepository.GetActiveAsync(_caseId, Arg.Any<CancellationToken>()).Returns(stuck);

        // Act
        Result<Guid> result = await _handler.Handle(new RequestCaseAnalysisCommand(_caseId), CancellationToken.None);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        stuck.Status.ShouldBe(AnalysisRunStatus.Failed);
        stuck.FailureCode.ShouldBe(AnalysisRunErrors.Abandoned.Code);
        _runRepository.Received(1).Insert(Arg.Is<AnalysisRun>(r => r.Id == result.Value));

        // The abandon is saved before the new run, which the one-active-run index would reject.
        await _unitOfWork.Received(2).SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
