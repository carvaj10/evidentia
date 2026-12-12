namespace Evidentia.Common.Domain;

public static class CommonErrorCatalog
{
    public static readonly IReadOnlyDictionary<string, ErrorCatalogEntry> Entries = new Dictionary<string, ErrorCatalogEntry>
    {
        ["General.Null"] = new(
            ErrorType.Failure,
            "Se proporcionó un valor nulo",
            "Null value was provided"),

        ["Security.Unauthenticated"] = new(
            ErrorType.Unauthorized,
            "Debes iniciar sesión",
            "You must sign in"),

        ["Security.Forbidden"] = new(
            ErrorType.Forbidden,
            "No tienes permiso para realizar esta acción",
            "You are not allowed to perform this action"),

        ["Security.ClientHeaderRequired"] = new(
            ErrorType.Problem,
            "Falta la cabecera {header} en la petición",
            "The request is missing the {header} header"),

        ["Email.NotConfigured"] = new(
            ErrorType.Failure,
            "El envío de correos no está configurado",
            "Email sending is not configured"),

        ["Email.InvalidRecipient"] = new(
            ErrorType.Problem,
            "Alguna de las direcciones de correo no es válida",
            "One of the email addresses is not valid"),

        ["Email.TooManyRecipients"] = new(
            ErrorType.Problem,
            "Un correo admite como máximo {max} destinatarios",
            "An email accepts at most {max} recipients"),

        ["Email.Rejected"] = new(
            ErrorType.Failure,
            "El servicio de correo rechazó el mensaje",
            "The email service rejected the message"),

        ["Sms.InvalidPhoneNumber"] = new(
            ErrorType.Problem,
            "El número de teléfono no es válido: debe incluir el indicativo del país, por ejemplo +57",
            "The phone number is not valid: it must include the country code, for example +57"),

        ["Sms.Rejected"] = new(
            ErrorType.Failure,
            "El servicio de SMS rechazó el mensaje",
            "The SMS service rejected the message"),
    };
}
