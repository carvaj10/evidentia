using Evidentia.Common.Domain;

namespace Evidentia.Modules.Evidences.Domain.Evidences;

public static class EvidenceErrorCatalog
{
    public static readonly IReadOnlyDictionary<string, ErrorCatalogEntry> Entries = new Dictionary<string, ErrorCatalogEntry>
    {
        ["Evidences.NotFound"] = new(
            ErrorType.NotFound,
            "No se encontró la evidencia {evidenceId}",
            "Evidence {evidenceId} was not found"),

        ["Evidences.Duplicate"] = new(
            ErrorType.Conflict,
            "Este archivo ya está en el caso, con el nombre {fileName}",
            "This file is already in the case, named {fileName}"),

        ["Evidences.LimitReached"] = new(
            ErrorType.Problem,
            "Un caso admite como máximo {max} evidencias",
            "A case allows at most {max} evidences"),

        ["Evidences.ContentMismatch"] = new(
            ErrorType.Problem,
            "El contenido del archivo no corresponde a su extensión",
            "The file content does not match its extension"),

        ["Evidences.InvalidStatus"] = new(
            ErrorType.Conflict,
            "La evidencia {evidenceId} está en estado {status} y no admite esta acción",
            "Evidence {evidenceId} is {status} and does not allow this action"),

        ["Evidences.ExtractionFailed"] = new(
            ErrorType.Problem,
            "No se pudo leer el archivo: puede estar dañado, protegido con contraseña o en un formato no soportado",
            "The file could not be read: it may be damaged, password-protected or in an unsupported format"),

        ["Evidences.DocumentEngineUnavailable"] = new(
            ErrorType.Failure,
            "El servicio que lee los documentos no está disponible. Intenta de nuevo más tarde",
            "The document reading service is unavailable. Try again later"),

        ["Evidences.CannotDelete"] = new(
            ErrorType.Forbidden,
            "Solo quien subió la evidencia o quien creó el caso puede borrarla",
            "Only whoever uploaded the evidence, or the case owner, can delete it"),

        ["Evidences.AnalysisInProgress"] = new(
            ErrorType.Conflict,
            "No se puede borrar una evidencia mientras se analiza el caso",
            "An evidence can't be deleted while the case is being analyzed"),

        ["Evidences.FileMissing"] = new(
            ErrorType.Failure,
            "El archivo de la evidencia {evidenceId} no está disponible",
            "The file of evidence {evidenceId} is not available"),
    };
}
