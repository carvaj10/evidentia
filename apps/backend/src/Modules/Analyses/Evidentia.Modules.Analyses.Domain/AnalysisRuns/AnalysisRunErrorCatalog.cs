using Evidentia.Common.Domain;

namespace Evidentia.Modules.Analyses.Domain.AnalysisRuns;

public static class AnalysisRunErrorCatalog
{
    public static readonly IReadOnlyDictionary<string, ErrorCatalogEntry> Entries = new Dictionary<string, ErrorCatalogEntry>
    {
        ["Analyses.AlreadyRunning"] = new(
            ErrorType.Conflict,
            "El caso ya se está analizando",
            "The case is already being analyzed"),

        ["Analyses.NoProcessedEvidence"] = new(
            ErrorType.Problem,
            "El caso no tiene evidencias procesadas para analizar",
            "The case has no processed evidence to analyze"),

        ["Analyses.InvalidStatus"] = new(
            ErrorType.Conflict,
            "El análisis {runId} está en estado {status}",
            "Analysis {runId} is {status}"),

        ["Analyses.Rejected"] = new(
            ErrorType.Problem,
            "El motor de IA no pudo analizar el caso",
            "The AI engine could not analyze the case"),

        ["Analyses.AiEngineUnavailable"] = new(
            ErrorType.Failure,
            "El motor de IA no está disponible. Inténtalo de nuevo más tarde",
            "The AI engine is unavailable. Try again later"),

        ["Analyses.Abandoned"] = new(
            ErrorType.Failure,
            "El análisis se detuvo sin terminar y se reemplazó por uno nuevo",
            "The analysis stopped before finishing and was replaced by a new one"),
    };
}
