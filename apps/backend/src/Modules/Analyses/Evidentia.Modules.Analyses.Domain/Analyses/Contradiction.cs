namespace Evidentia.Modules.Analyses.Domain.Analyses;

public sealed record Contradiction(
    string StatementA,
    string StatementB,
    string? Explanation,
    IReadOnlyList<Citation> Citations);
