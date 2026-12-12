namespace Evidentia.Modules.Identity.Application.Abstractions.Authentication;

// What a validated Google ID token says about the person (claims sub, email, email_verified,
// name, picture).
public sealed record GoogleIdentity(string Subject, string Email, bool EmailVerified, string Name, Uri? PictureUrl);
