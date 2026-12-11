namespace Evidentia.Modules.Analyses.Domain.Analyses;

// An AgentReport that went through CitationVerifier: only CitationVerifier creates one, so an
// Analysis can't be built from an unchecked report. The counts are for logs and metrics.
public sealed class VerifiedReport
{
    internal VerifiedReport(AgentReport report, int discardedCitations, int discardedItems)
    {
        Report = report;
        DiscardedCitations = discardedCitations;
        DiscardedItems = discardedItems;
    }

    public AgentReport Report { get; }

    public int DiscardedCitations { get; }

    // Findings, contradictions and timeline events dropped for lack of a valid citation.
    public int DiscardedItems { get; }
}
