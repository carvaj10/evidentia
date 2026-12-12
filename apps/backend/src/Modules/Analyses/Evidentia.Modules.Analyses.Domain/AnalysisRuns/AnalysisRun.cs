using Evidentia.Common.Domain;

namespace Evidentia.Modules.Analyses.Domain.AnalysisRuns;

// One press of "Analyze": the background work analyzes the evidences that have no document
// analysis yet, then the whole case. Queued → Running → Completed | Failed.
//
// Every step forward is saved, which also moves UpdatedAt: a run that has not moved for
// AbandonedAfter is taken as abandoned (its background work died after exhausting its retries),
// and a new request closes it instead of being blocked by it forever.
public sealed class AnalysisRun : Entity
{
    // Longer than the slowest step: one ai-engine call, capped below Wolverine's 15-minute
    // handler timeout (AiEngineOptions), plus Wolverine's retry cooldowns.
    public static readonly TimeSpan AbandonedAfter = TimeSpan.FromMinutes(30);

    private AnalysisRun()
    {
    }

    public Guid CaseId { get; private set; }

    public Guid RequestedBy { get; private set; }

    public AnalysisRunStatus Status { get; private set; }

    // Catalog code of the failure while Status is Failed.
    public string? FailureCode { get; private set; }

    public AnalysisRunStep Step { get; private set; }

    public int DocumentsAnalyzed { get; private set; }

    public int DocumentsTotal { get; private set; }

    public bool IsActive => Status is AnalysisRunStatus.Queued or AnalysisRunStatus.Running;

    public static AnalysisRun Request(Guid caseId, Guid requestedBy)
    {
        var run = new AnalysisRun
        {
            CaseId = caseId,
            RequestedBy = requestedBy,
            Status = AnalysisRunStatus.Queued,
            Step = AnalysisRunStep.Documents,
        };

        run.Raise(new AnalysisRunRequestedDomainEvent(run.Id, caseId));

        return run;
    }

    // A redelivered message finds the run already running and goes on; a finished one is left alone.
    public Result Start()
    {
        if (!IsActive)
        {
            return Result.Failure(AnalysisRunErrors.InvalidStatus(Id, Status));
        }

        Status = AnalysisRunStatus.Running;

        return Result.Success();
    }

    public bool IsAbandoned(DateTime utcNow) => IsActive && UpdatedAt < utcNow - AbandonedAfter;

    // done of total documents have a document analysis (this run's or an earlier one's).
    public Result RecordDocumentsAnalyzed(int done, int total)
    {
        if (Status is not AnalysisRunStatus.Running || Step is not AnalysisRunStep.Documents)
        {
            return Result.Failure(AnalysisRunErrors.InvalidStatus(Id, Status));
        }

        ArgumentOutOfRangeException.ThrowIfNegative(done);
        ArgumentOutOfRangeException.ThrowIfLessThan(total, done);

        DocumentsAnalyzed = done;
        DocumentsTotal = total;
        Raise(new AnalysisRunProgressedDomainEvent(Id, CaseId, Step, done, total));

        return Result.Success();
    }

    public Result StartCaseStep()
    {
        if (Status is not AnalysisRunStatus.Running)
        {
            return Result.Failure(AnalysisRunErrors.InvalidStatus(Id, Status));
        }

        if (Step is AnalysisRunStep.Case)
        {
            return Result.Success(); // redelivered: already in the case step
        }

        Step = AnalysisRunStep.Case;
        Raise(new AnalysisRunProgressedDomainEvent(Id, CaseId, Step, DocumentsAnalyzed, DocumentsTotal));

        return Result.Success();
    }

    public Result Complete()
    {
        if (Status is not AnalysisRunStatus.Running)
        {
            return Result.Failure(AnalysisRunErrors.InvalidStatus(Id, Status));
        }

        Status = AnalysisRunStatus.Completed;
        Raise(new AnalysisRunCompletedDomainEvent(Id, CaseId));

        return Result.Success();
    }

    // A queued run can fail too: its first message may find nothing to analyze.
    public Result Fail(Error reason)
    {
        ArgumentNullException.ThrowIfNull(reason);

        if (!IsActive)
        {
            return Result.Failure(AnalysisRunErrors.InvalidStatus(Id, Status));
        }

        Status = AnalysisRunStatus.Failed;
        FailureCode = reason.Code;
        Raise(new AnalysisRunFailedDomainEvent(Id, CaseId, reason.Code));

        return Result.Success();
    }

    public Result Abandon(DateTime utcNow)
    {
        if (!IsAbandoned(utcNow))
        {
            return Result.Failure(AnalysisRunErrors.InvalidStatus(Id, Status));
        }

        Status = AnalysisRunStatus.Failed;
        FailureCode = AnalysisRunErrors.Abandoned.Code;
        Raise(new AnalysisRunFailedDomainEvent(Id, CaseId, FailureCode));

        return Result.Success();
    }
}
