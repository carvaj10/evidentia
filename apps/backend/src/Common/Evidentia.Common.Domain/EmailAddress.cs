namespace Evidentia.Common.Domain;

// Emails are compared case-insensitively everywhere (users, case invitations): they are stored
// and compared in this normalized form.
public static class EmailAddress
{
    public static string Normalize(string email)
    {
        ArgumentNullException.ThrowIfNull(email);

        return email.Trim().ToLowerInvariant();
    }
}
