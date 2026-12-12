using Evidentia.Common.Domain;
using Evidentia.Modules.Analyses.Domain.AnalysisRuns;

namespace Evidentia.Modules.Analyses.UnitTests.Domain;

public sealed class AnalysisRunTests
{
    private static readonly Guid CaseId = Guid.NewGuid();
    private static readonly Guid UserId = Guid.NewGuid();

    [Fact]
    public void Request_Should_QueueTheRun_AndRaiseRequested()
    {
        // Act
        var run = AnalysisRun.Request(CaseId, UserId);

        // Assert
        run.Status.ShouldBe(AnalysisRunStatus.Queued);
        run.IsActive.ShouldBeTrue();
        run.RequestedBy.ShouldBe(UserId);
        run.DomainEvents.OfType<AnalysisRunRequestedDomainEvent>().Single().CaseId.ShouldBe(CaseId);
    }

    [Fact]
    public void Start_Should_AllowARedelivery_WhileRunning()
    {
        // Arrange
        var run = AnalysisRun.Request(CaseId, UserId);

        // Act
        Result first = run.Start();
        Result again = run.Start();

        // Assert
        first.IsSuccess.ShouldBeTrue();
        again.IsSuccess.ShouldBeTrue();
        run.Status.ShouldBe(AnalysisRunStatus.Running);
    }

    [Fact]
    public void Complete_Should_FinishTheRun_AndRaiseCompleted()
    {
        // Arrange
        var run = AnalysisRun.Request(CaseId, UserId);
        run.Start();

        // Act
        Result result = run.Complete();

        // Assert
        result.IsSuccess.ShouldBeTrue();
        run.Status.ShouldBe(AnalysisRunStatus.Completed);
        run.IsActive.ShouldBeFalse();
        run.DomainEvents.OfType<AnalysisRunCompletedDomainEvent>().ShouldHaveSingleItem();
    }

    [Fact]
    public void Fail_Should_KeepTheReason_AndRaiseFailed()
    {
        // Arrange
        var run = AnalysisRun.Request(CaseId, UserId);
        run.Start();

        // Act
        Result result = run.Fail(AnalysisRunErrors.AiEngineUnavailable);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        run.Status.ShouldBe(AnalysisRunStatus.Failed);
        run.FailureCode.ShouldBe("Analyses.AiEngineUnavailable");
        run.DomainEvents.OfType<AnalysisRunFailedDomainEvent>().Single().ErrorCode.ShouldBe("Analyses.AiEngineUnavailable");
    }

    [Fact]
    public void Complete_Should_Fail_WhenTheRunDidNotStart()
    {
        // Arrange
        var run = AnalysisRun.Request(CaseId, UserId);

        // Act
        Result result = run.Complete();

        // Assert
        result.Error.ShouldBe(AnalysisRunErrors.InvalidStatus(run.Id, AnalysisRunStatus.Queued));
    }

    [Fact]
    public void Start_Should_Fail_WhenTheRunAlreadyFinished()
    {
        // Arrange
        var run = AnalysisRun.Request(CaseId, UserId);
        run.Start();
        run.Complete();

        // Act
        Result result = run.Start();

        // Assert
        result.Error.ShouldBe(AnalysisRunErrors.InvalidStatus(run.Id, AnalysisRunStatus.Completed));
    }

    [Fact]
    public void Fail_Should_CloseAQueuedRun()
    {
        // Arrange
        var run = AnalysisRun.Request(CaseId, UserId);

        // Act
        Result result = run.Fail(AnalysisRunErrors.NoProcessedEvidence);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        run.Status.ShouldBe(AnalysisRunStatus.Failed);
    }

    [Fact]
    public void Fail_Should_Fail_WhenTheRunAlreadyFinished()
    {
        // Arrange
        var run = AnalysisRun.Request(CaseId, UserId);
        run.Start();
        run.Complete();

        // Act
        Result result = run.Fail(AnalysisRunErrors.AiEngineUnavailable);

        // Assert
        result.Error.ShouldBe(AnalysisRunErrors.InvalidStatus(run.Id, AnalysisRunStatus.Completed));
        run.Status.ShouldBe(AnalysisRunStatus.Completed);
    }

    [Fact]
    public void RecordDocumentsAnalyzed_Should_KeepTheProgress_AndRaiseProgressed()
    {
        // Arrange
        var run = AnalysisRun.Request(CaseId, UserId);
        run.Start();

        // Act
        Result result = run.RecordDocumentsAnalyzed(2, 3);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        run.DocumentsAnalyzed.ShouldBe(2);
        run.DocumentsTotal.ShouldBe(3);
        AnalysisRunProgressedDomainEvent progressed = run.DomainEvents.OfType<AnalysisRunProgressedDomainEvent>().Single();
        progressed.Step.ShouldBe(AnalysisRunStep.Documents);
        progressed.Done.ShouldBe(2);
        progressed.Total.ShouldBe(3);
    }

    [Fact]
    public void RecordDocumentsAnalyzed_Should_Fail_InTheCaseStep()
    {
        // Arrange
        var run = AnalysisRun.Request(CaseId, UserId);
        run.Start();
        run.StartCaseStep();

        // Act
        Result result = run.RecordDocumentsAnalyzed(1, 1);

        // Assert
        result.Error.ShouldBe(AnalysisRunErrors.InvalidStatus(run.Id, AnalysisRunStatus.Running));
    }

    [Fact]
    public void StartCaseStep_Should_RaiseProgressedOnce_WhenRedelivered()
    {
        // Arrange
        var run = AnalysisRun.Request(CaseId, UserId);
        run.Start();
        run.RecordDocumentsAnalyzed(2, 2);
        run.ClearDomainEvents();

        // Act
        Result first = run.StartCaseStep();
        Result again = run.StartCaseStep();

        // Assert
        first.IsSuccess.ShouldBeTrue();
        again.IsSuccess.ShouldBeTrue();
        run.Step.ShouldBe(AnalysisRunStep.Case);
        AnalysisRunProgressedDomainEvent progressed = run.DomainEvents.OfType<AnalysisRunProgressedDomainEvent>().Single();
        progressed.Step.ShouldBe(AnalysisRunStep.Case);
        progressed.Done.ShouldBe(2);
    }

    [Theory]
    [InlineData(29, false)]
    [InlineData(31, true)]
    public void IsAbandoned_Should_DependOnTheTimeWithoutProgress(int minutesStill, bool expected)
    {
        // Arrange
        var lastUpdate = new DateTime(2026, 12, 1, 10, 0, 0, DateTimeKind.Utc);
        var run = AnalysisRun.Request(CaseId, UserId);
        run.Start();
        run.SetUpdatedAt(lastUpdate);

        // Act
        bool abandoned = run.IsAbandoned(lastUpdate.AddMinutes(minutesStill));

        // Assert
        abandoned.ShouldBe(expected);
    }

    [Fact]
    public void Abandon_Should_FailTheRun_WhenItStoppedMoving()
    {
        // Arrange
        var lastUpdate = new DateTime(2026, 12, 1, 10, 0, 0, DateTimeKind.Utc);
        var run = AnalysisRun.Request(CaseId, UserId);
        run.Start();
        run.SetUpdatedAt(lastUpdate);

        // Act
        Result result = run.Abandon(lastUpdate.AddHours(1));

        // Assert
        result.IsSuccess.ShouldBeTrue();
        run.Status.ShouldBe(AnalysisRunStatus.Failed);
        run.FailureCode.ShouldBe(AnalysisRunErrors.Abandoned.Code);
        run.DomainEvents.OfType<AnalysisRunFailedDomainEvent>().Single().ErrorCode.ShouldBe(AnalysisRunErrors.Abandoned.Code);
    }

    [Fact]
    public void Abandon_Should_Fail_WhileTheRunMoves()
    {
        // Arrange
        var lastUpdate = new DateTime(2026, 12, 1, 10, 0, 0, DateTimeKind.Utc);
        var run = AnalysisRun.Request(CaseId, UserId);
        run.SetUpdatedAt(lastUpdate);

        // Act
        Result result = run.Abandon(lastUpdate.AddMinutes(5));

        // Assert
        result.IsFailure.ShouldBeTrue();
        run.Status.ShouldBe(AnalysisRunStatus.Queued);
    }
}
