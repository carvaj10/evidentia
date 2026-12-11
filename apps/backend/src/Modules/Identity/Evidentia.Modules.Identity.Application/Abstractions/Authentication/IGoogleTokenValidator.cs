using Evidentia.Common.Domain;

namespace Evidentia.Modules.Identity.Application.Abstractions.Authentication;

// Validates the credential (ID token) returned by the "Sign in with Google" button: signature
// with Google's keys, audience = our client id, issuer and expiry.
public interface IGoogleTokenValidator
{
    Task<Result<GoogleIdentity>> ValidateAsync(string credential, CancellationToken cancellationToken = default);
}
