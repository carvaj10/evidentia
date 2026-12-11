using System.Globalization;
using Evidentia.Modules.Analyses.Domain.Analyses;

namespace Evidentia.Modules.Analyses.Infrastructure.AiEngine;

// From what the ai-engine wrote to an AgentReport. A language model's output is not always
// well formed: a malformed item (no title, unknown severity, bad date) is dropped, not the whole
// report. Citations are only shaped here; CitationVerifier checks them against the text.
internal static class AgentReportMapper
{
    private static readonly Dictionary<string, AnalysisAgent> Agents = Parse<AnalysisAgent>();

    private static readonly Dictionary<string, Severity> Severities = Parse<Severity>();

    private static readonly Dictionary<string, CitationSource> Sources = Parse<CitationSource>();

    // null when the agent is not one of the contract's.
    public static AgentReport? Map(AnalysisDto? dto, AnalysisAgent? expectedAgent = null)
    {
        if (dto is null)
        {
            return null;
        }

        AnalysisAgent? agent = dto.Agent is not null && Agents.TryGetValue(dto.Agent, out AnalysisAgent parsed)
            ? parsed
            : expectedAgent;

        if (agent is null)
        {
            return null;
        }

        return new AgentReport(
            agent.Value,
            Text(dto.Summary),
            dto.Confidence is >= 0 and <= 1 ? dto.Confidence : null,
            Items(dto.Findings, MapFinding),
            Items(dto.Contradictions, MapContradiction),
            Items(dto.Timeline, MapTimelineEvent),
            Items(dto.Gaps, MapGap));
    }

    private static Finding? MapFinding(FindingDto finding)
    {
        string? title = Text(finding.Title);

        if (title is null || finding.Severity is null || !Severities.TryGetValue(finding.Severity, out Severity severity))
        {
            return null;
        }

        return new Finding(title, Text(finding.Detail), severity, Items(finding.Citations, MapCitation));
    }

    private static Contradiction? MapContradiction(ContradictionDto contradiction)
    {
        string? statementA = Text(contradiction.StatementA);
        string? statementB = Text(contradiction.StatementB);

        return statementA is null || statementB is null
            ? null
            : new Contradiction(statementA, statementB, Text(contradiction.Explanation), Items(contradiction.Citations, MapCitation));
    }

    private static TimelineEvent? MapTimelineEvent(TimelineEventDto timelineEvent)
    {
        string? description = Text(timelineEvent.Description);

        if (description is null
            || !DateTimeOffset.TryParse(
                timelineEvent.Timestamp,
                CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal,
                out DateTimeOffset timestamp))
        {
            return null;
        }

        return new TimelineEvent(timestamp, description, Items(timelineEvent.Citations, MapCitation));
    }

    private static Gap? MapGap(GapDto gap)
    {
        string? title = Text(gap.Title);

        if (title is null)
        {
            return null;
        }

        // Severity is optional for a gap: an unknown one is left out, the gap stays.
        Severity? severity = gap.Severity is not null && Severities.TryGetValue(gap.Severity, out Severity parsed) ? parsed : null;

        return new Gap(title, Text(gap.Detail), severity);
    }

    private static Citation? MapCitation(CitationDto citation)
    {
        string? quote = Text(citation.Quote);

        if (quote is null || citation.Source is null || !Sources.TryGetValue(citation.Source, out CitationSource source))
        {
            return null;
        }

        if (source is CitationSource.Description)
        {
            return new Citation(source, null, null, quote);
        }

        return Guid.TryParse(citation.EvidenceId, out Guid evidenceId) && citation.Page is >= 1
            ? new Citation(source, evidenceId, citation.Page, quote)
            : null;
    }

    private static List<TItem> Items<TDto, TItem>(IReadOnlyList<TDto?>? items, Func<TDto, TItem?> map)
        where TDto : class
        where TItem : class =>
        items is null ? [] : [.. items.OfType<TDto>().Select(map).OfType<TItem>()];

    private static string? Text(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    // The contract's values are the snake_case names of the members (Severity.High → "high").
    private static Dictionary<string, TEnum> Parse<TEnum>()
        where TEnum : struct, Enum =>
        Enum.GetValues<TEnum>().ToDictionary(
            value => System.Text.Json.JsonNamingPolicy.SnakeCaseLower.ConvertName(value.ToString()),
            StringComparer.OrdinalIgnoreCase);
}
