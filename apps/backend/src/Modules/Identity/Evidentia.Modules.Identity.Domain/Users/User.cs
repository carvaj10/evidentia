using Evidentia.Common.Domain;

namespace Evidentia.Modules.Identity.Domain.Users;

// A person who signed in with Google. Identified by Google's "sub" (stable for the account),
// never by the email, which the owner of the account can change.
public sealed class User : Entity
{
    public const int NameMaxLength = 200;

    private User()
    {
    }

    public string GoogleSubject { get; private set; } = string.Empty;

    public string Email { get; private set; } = string.Empty;

    public string Name { get; private set; } = string.Empty;

    public Uri? PictureUrl { get; private set; }

    public UserRole Role { get; private set; }

    public DateTime LastSignInAt { get; private set; }

    public static User Create(string googleSubject, string email, string name, Uri? pictureUrl, UserRole role, DateTime utcNow)
    {
        return new User
        {
            GoogleSubject = googleSubject,
            Email = EmailAddress.Normalize(email),
            Name = Truncate(name),
            PictureUrl = pictureUrl,
            Role = role,
            LastSignInAt = utcNow,
        };
    }

    // Google is the source of truth for the profile: refreshed on every sign-in.
    public void RecordSignIn(string email, string name, Uri? pictureUrl, UserRole role, DateTime utcNow)
    {
        Email = EmailAddress.Normalize(email);
        Name = Truncate(name);
        PictureUrl = pictureUrl;
        Role = role;
        LastSignInAt = utcNow;
    }

    // The display name comes from Google: cut it rather than fail the sign-in.
    private static string Truncate(string name) =>
        name.Length <= NameMaxLength ? name : name[..NameMaxLength];
}
