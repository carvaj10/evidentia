namespace Evidentia.Common.Domain;

// One entry per Error.Code, holding the ES/EN message templates ("..." with {paramName}
// placeholders matching Error.Parameters keys). Each module exposes its own fragment
// ({Entity}ErrorCatalog.Entries) next to its {Entity}Errors.cs file; the API's error-catalog
// endpoint merges every fragment into the single catalog served to the frontend.
public sealed record ErrorCatalogEntry(ErrorType Type, string Es, string En);
