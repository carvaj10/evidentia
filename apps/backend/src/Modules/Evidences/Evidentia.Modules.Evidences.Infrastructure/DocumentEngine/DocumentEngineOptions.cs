namespace Evidentia.Modules.Evidences.Infrastructure.DocumentEngine;

// modules.evidences.json, overridable with Evidences__DocumentEngine__BaseUrl and friends.
public sealed class DocumentEngineOptions
{
    public const string SectionName = "Evidences:DocumentEngine";

    public string BaseUrl { get; set; } = string.Empty;

    // Per attempt. The client tries up to three times.
    public int TimeoutSeconds { get; set; } = 120;

    public bool ExtractOnUpload { get; set; } = true;
}
