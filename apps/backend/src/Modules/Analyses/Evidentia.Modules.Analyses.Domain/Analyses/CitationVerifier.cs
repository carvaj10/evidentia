namespace Evidentia.Modules.Analyses.Domain.Analyses;

// Nothing reaches the user that the documents (or the case description) don't say: a citation
// whose quote is not in the cited text is dropped, and so is a statement left without support.
// - Finding and timeline event: at least one valid citation.
// - Contradiction: at least two (one per side).
// - Gaps and the summary are kept: they cite nothing.
public static class CitationVerifier
{
    // Shorter quotes ("sí", "no", "$5") match almost anything: they prove nothing.
    public const int MinQuoteLength = 4;

    public static VerifiedReport Verify(AgentReport report, CitationSources sources)
    {
        ArgumentNullException.ThrowIfNull(report);
        ArgumentNullException.ThrowIfNull(sources);

        int discardedCitations = 0;
        int discardedItems = 0;

        List<Finding> findings = Keep(report.Findings, f => f.Citations, (f, c) => f with { Citations = c }, minimum: 1);
        List<Contradiction> contradictions =
            Keep(report.Contradictions, c => c.Citations, (c, kept) => c with { Citations = kept }, minimum: 2);
        List<TimelineEvent> timeline = Keep(report.Timeline, e => e.Citations, (e, c) => e with { Citations = c }, minimum: 1);

        AgentReport verified = report with
        {
            Findings = findings,
            Contradictions = contradictions,
            Timeline = timeline,
            Gaps = [.. report.Gaps],
        };

        return new VerifiedReport(verified, discardedCitations, discardedItems);

        List<T> Keep<T>(
            IReadOnlyList<T> items,
            Func<T, IReadOnlyList<Citation>> citationsOf,
            Func<T, IReadOnlyList<Citation>, T> withCitations,
            int minimum)
        {
            List<T> kept = [];

            foreach (T item in items)
            {
                IReadOnlyList<Citation> citations = citationsOf(item);
                List<Citation> valid = [.. citations.Where(sources.Contains)];
                discardedCitations += citations.Count - valid.Count;

                if (valid.Count >= minimum)
                {
                    kept.Add(withCitations(item, valid));
                }
                else
                {
                    discardedItems++;
                }
            }

            return kept;
        }
    }
}
