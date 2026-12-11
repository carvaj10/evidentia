namespace Evidentia.Common.Domain;

// Permanent failures of IEmailSender (Amazon SES). Texts in CommonErrorCatalog.
public static class EmailErrors
{
    public static readonly Error NotConfigured = Error.Failure("Email.NotConfigured");

    public static readonly Error InvalidRecipient = Error.Problem("Email.InvalidRecipient");

    public static readonly Error Rejected = Error.Failure("Email.Rejected");

    public static Error TooManyRecipients(int max) => Error.Problem("Email.TooManyRecipients", new { max });
}
