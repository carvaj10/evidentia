namespace Evidentia.Modules.Evidences.Application.Abstractions.DocumentEngine;

// Pages are numbered from 1 and unique (the client checks the engine's answer).
public sealed record DocumentExtraction(IReadOnlyList<ExtractedPage> Pages);

public sealed record ExtractedPage(int Number, string Text);
