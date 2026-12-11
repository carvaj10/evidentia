namespace Evidentia.Modules.Analyses.Domain.Analyses;

public sealed record TimelineEvent(DateTimeOffset Timestamp, string Description, IReadOnlyList<Citation> Citations);
