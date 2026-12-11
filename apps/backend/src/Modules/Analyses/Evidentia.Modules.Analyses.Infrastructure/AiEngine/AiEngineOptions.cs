namespace Evidentia.Modules.Analyses.Infrastructure.AiEngine;

// modules.analyses.json, overridable with Analyses__AiEngine__BaseUrl and friends.
public sealed class AiEngineOptions
{
    public const string SectionName = "Analyses:AiEngine";

    public string BaseUrl { get; set; } = string.Empty;

    // Per attempt: a case analysis runs several agents. Under 14 minutes
    // (EngineHttpClientExtensions.MaxCallDuration).
    public int TimeoutSeconds { get; set; } = 600;
}
