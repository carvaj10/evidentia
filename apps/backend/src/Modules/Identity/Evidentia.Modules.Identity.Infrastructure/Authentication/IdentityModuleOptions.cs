namespace Evidentia.Modules.Identity.Infrastructure.Authentication;

// Section "Identity" of modules.identity.json (environment variables Identity__...).
public sealed class IdentityModuleOptions
{
    public const string SectionName = "Identity";

    public GoogleOptions Google { get; init; } = new();

    // Evidentia team members. Each entry may hold several emails separated by commas, so a
    // single environment variable (Identity__TeamEmails__0) can carry the whole list.
    public IReadOnlyList<string> TeamEmails { get; init; } = [];

    public DevSignInOptions DevSignIn { get; init; } = new();

    public sealed class GoogleOptions
    {
        // OAuth client id ("....apps.googleusercontent.com"). Public: it is also in the frontend.
        // No client secret is needed - the backend only validates ID tokens.
        public string ClientId { get; init; } = string.Empty;
    }

    public sealed class DevSignInOptions
    {
        // Accepts "dev:{email}" as a credential, without Google. Local development and tests
        // only: startup fails if it is enabled in Production.
        public bool Enabled { get; init; }
    }
}
