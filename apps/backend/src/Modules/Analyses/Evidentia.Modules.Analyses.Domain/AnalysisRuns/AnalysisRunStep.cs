namespace Evidentia.Modules.Analyses.Domain.AnalysisRuns;

// Documents: one evidence at a time, those without a document analysis yet. Case: the whole case.
public enum AnalysisRunStep
{
    Documents,
    Case,
}
