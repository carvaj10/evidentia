namespace Evidentia.Common.Application.Notifications;

// TextBody is the plain-text alternative for clients that do not render HTML. The sender comes
// from configuration (Aws:Ses:FromAddress / FromName), never from the caller.
public sealed record EmailMessage(
    IReadOnlyList<string> To,
    string Subject,
    string HtmlBody,
    string? TextBody = null);
