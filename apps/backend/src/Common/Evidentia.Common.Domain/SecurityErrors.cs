namespace Evidentia.Common.Domain;

// Errors raised by the host's security pipeline (authentication, authorization, CSRF guard),
// not by a module. Texts in CommonErrorCatalog.
public static class SecurityErrors
{
    public static readonly Error Unauthenticated = Error.Unauthorized("Security.Unauthenticated");

    public static readonly Error Forbidden = Error.Forbidden("Security.Forbidden");

    public static Error ClientHeaderRequired(string header) =>
        Error.Problem("Security.ClientHeaderRequired", new { header });
}
