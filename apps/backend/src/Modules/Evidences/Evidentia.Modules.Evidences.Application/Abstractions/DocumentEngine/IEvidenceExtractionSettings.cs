namespace Evidentia.Modules.Evidences.Application.Abstractions.DocumentEngine;

// Evidences:DocumentEngine:ExtractOnUpload. Off, a new evidence stays "uploaded" until someone
// asks for its extraction (POST .../extract): useful while the engine can't extract yet, and how
// the integration tests run (they never call the real engine).
public interface IEvidenceExtractionSettings
{
    bool ExtractOnUpload { get; }
}
