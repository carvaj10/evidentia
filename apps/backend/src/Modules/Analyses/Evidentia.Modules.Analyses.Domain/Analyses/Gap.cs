namespace Evidentia.Modules.Analyses.Domain.Analyses;

// Something the case lacks (a written complaint to the company, a receipt...). Nothing to cite:
// it is about what is missing.
public sealed record Gap(string Title, string? Detail, Severity? Severity);
