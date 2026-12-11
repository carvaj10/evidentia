using Evidentia.Common.Domain;

namespace Evidentia.Modules.Identity.Domain.Users;

public static class UserErrorCatalog
{
    public static readonly IReadOnlyDictionary<string, ErrorCatalogEntry> Entries = new Dictionary<string, ErrorCatalogEntry>
    {
        ["Identity.InvalidGoogleToken"] = new(
            ErrorType.Unauthorized,
            "No se pudo validar el inicio de sesión con Google. Inténtalo de nuevo",
            "The Google sign-in could not be validated. Please try again"),

        ["Identity.EmailNotVerified"] = new(
            ErrorType.Unauthorized,
            "Tu cuenta de Google no tiene el correo verificado",
            "Your Google account email is not verified"),

        ["Identity.GoogleSignInNotConfigured"] = new(
            ErrorType.Failure,
            "El inicio de sesión con Google no está configurado",
            "Google sign-in is not configured"),

        ["Identity.GoogleUnavailable"] = new(
            ErrorType.Failure,
            "No pudimos comunicarnos con Google. Inténtalo de nuevo en unos minutos",
            "Google could not be reached. Please try again in a few minutes"),

        ["Identity.UserNotFound"] = new(
            ErrorType.NotFound,
            "No se encontró el usuario {userId}",
            "User {userId} was not found"),
    };
}
