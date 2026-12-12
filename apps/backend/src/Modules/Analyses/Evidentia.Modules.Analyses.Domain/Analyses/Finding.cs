namespace Evidentia.Modules.Analyses.Domain.Analyses;

public sealed record Finding(string Title, string? Detail, Severity Severity, IReadOnlyList<Citation> Citations);
