using Evidentia.Common.Domain;
using Evidentia.Modules.Analyses.Domain.AnalysisRuns;
using Evidentia.Modules.Cases.Domain.Cases;
using Evidentia.Modules.Evidences.Domain.Evidences;
using Evidentia.Modules.Identity.Domain.Users;

namespace Evidentia.Api.Endpoints;

// Single catalog (Code -> { type, es, en }) shared with the frontend, which renders an error by
// looking up errors[i].code and filling the {placeholders} with errors[i].parameters.
// Every module adds its {Entity}ErrorCatalog.Entries to the Merge(...) call below.
internal static class ErrorCatalogEndpoint
{
    private static readonly Dictionary<string, ErrorCatalogEntry> Catalog = Merge(
        CommonErrorCatalog.Entries,
        ValidationErrorCatalog.Entries,
        UserErrorCatalog.Entries,
        CaseErrorCatalog.Entries,
        EvidenceErrorCatalog.Entries,
        AnalysisRunErrorCatalog.Entries);

    public static void MapErrorCatalogEndpoint(this IEndpointRouteBuilder app)
    {
        // Public: the frontend needs it before signing in (to show sign-in errors).
        app.MapGet("api/error-catalog", () => Results.Ok(Catalog))
            .AllowAnonymous()
            .WithName("GetErrorCatalog")
            .WithSummary("Get error catalog")
            .WithDescription("ES/EN message templates for every error code the API can return, keyed by code.")
            .WithTags("Errors")
            .Produces<Dictionary<string, ErrorCatalogEntry>>();
    }

    private static Dictionary<string, ErrorCatalogEntry> Merge(params IReadOnlyDictionary<string, ErrorCatalogEntry>[] fragments)
    {
        var merged = new Dictionary<string, ErrorCatalogEntry>();

        foreach (IReadOnlyDictionary<string, ErrorCatalogEntry> fragment in fragments)
        {
            foreach (KeyValuePair<string, ErrorCatalogEntry> entry in fragment)
            {
                if (!merged.TryAdd(entry.Key, entry.Value))
                {
                    throw new InvalidOperationException($"Duplicate error code in the error catalog: {entry.Key}");
                }
            }
        }

        return merged;
    }
}
