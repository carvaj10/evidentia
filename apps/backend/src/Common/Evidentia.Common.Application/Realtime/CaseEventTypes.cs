namespace Evidentia.Common.Application.Realtime;

// The event types allowed by packages/contracts/event.schema.json. Keep both in sync: changing
// this list is a contract change (its own PR, approved by the whole team).
public static class CaseEventTypes
{
    public const string EvidenceUploaded = "evidence.uploaded";
    public const string EvidenceProcessed = "evidence.processed";
    public const string EvidenceFailed = "evidence.failed";
    public const string AgentStarted = "agent.started";
    public const string AgentProgress = "agent.progress";
    public const string AgentCompleted = "agent.completed";
    public const string EvidenceDeleted = "evidence.deleted";
    public const string EvidenceAnalyzed = "evidence.analyzed";
    public const string AnalysisCompleted = "analysis.completed";
    public const string AnalysisFailed = "analysis.failed";
    public const string ReportReady = "report.ready";
}
