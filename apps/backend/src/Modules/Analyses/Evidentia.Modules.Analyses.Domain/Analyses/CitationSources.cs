namespace Evidentia.Modules.Analyses.Domain.Analyses;

// The texts an analysis may cite: what was sent to the ai-engine for it, and nothing else. A
// document analysis gets the pages of its evidence; a case analysis, those of every evidence.
public sealed class CitationSources
{
    private readonly string _description;
    private readonly Dictionary<(Guid EvidenceId, int Number), string> _pages = [];

    public CitationSources(string? caseDescription, IEnumerable<CitedPage> pages)
    {
        ArgumentNullException.ThrowIfNull(pages);

        _description = QuoteText.Normalize(caseDescription);

        foreach (CitedPage page in pages)
        {
            _pages[(page.EvidenceId, page.Number)] = QuoteText.Normalize(page.Text);
        }
    }

    public bool Contains(Citation citation)
    {
        ArgumentNullException.ThrowIfNull(citation);

        string quote = QuoteText.Normalize(citation.Quote);

        if (quote.Length < CitationVerifier.MinQuoteLength)
        {
            return false;
        }

        string? text = citation switch
        {
            { Source: CitationSource.Description } => _description,
            { Source: CitationSource.Evidence, EvidenceId: Guid evidenceId, Page: int page } =>
                _pages.GetValueOrDefault((evidenceId, page)),
            _ => null,
        };

        return text is not null && text.Contains(quote, StringComparison.Ordinal);
    }
}
