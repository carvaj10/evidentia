using Evidentia.Common.Domain;
using Evidentia.Modules.Identity.Application.Abstractions.Authentication;
using Evidentia.Modules.Identity.Domain.Users;
using Google.Apis.Auth;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Evidentia.Modules.Identity.Infrastructure.Authentication;

// GoogleJsonWebSignature checks the signature with Google's public keys, which the library
// downloads and caches. It also checks the issuer (accounts.google.com, with or without the
// https prefix), the expiry and the audience, which must be our client id.
internal sealed partial class GoogleTokenValidator(
    IOptionsMonitor<IdentityModuleOptions> options,
    ILogger<GoogleTokenValidator> logger)
    : IGoogleTokenValidator
{
    internal const string DevCredentialPrefix = "dev:";

    public async Task<Result<GoogleIdentity>> ValidateAsync(string credential, CancellationToken cancellationToken = default)
    {
        IdentityModuleOptions current = options.CurrentValue;

        if (current.DevSignIn.Enabled && credential.StartsWith(DevCredentialPrefix, StringComparison.Ordinal))
        {
            return ValidateDevCredential(credential[DevCredentialPrefix.Length..]);
        }

        if (string.IsNullOrWhiteSpace(current.Google.ClientId))
        {
            return Result.Failure<GoogleIdentity>(UserErrors.GoogleSignInNotConfigured);
        }

        var settings = new GoogleJsonWebSignature.ValidationSettings
        {
            Audience = [current.Google.ClientId],
        };

        try
        {
            GoogleJsonWebSignature.Payload payload = await GoogleJsonWebSignature.ValidateAsync(credential, settings);

            return new GoogleIdentity(
                payload.Subject,
                payload.Email,
                payload.EmailVerified,
                string.IsNullOrWhiteSpace(payload.Name) ? payload.Email : payload.Name,
                Uri.TryCreate(payload.Picture, UriKind.Absolute, out Uri? picture) ? picture : null);
        }
        catch (Exception exception) when (IsMalformedToken(exception))
        {
            LogInvalidToken(logger, exception.Message);

            return Result.Failure<GoogleIdentity>(UserErrors.InvalidGoogleToken);
        }
        catch (HttpRequestException exception)
        {
            // Google's keys could not be downloaded. Returned as a failure instead of thrown:
            // an exception would make Wolverine retry the request for minutes.
            LogGoogleUnavailable(logger, exception);

            return Result.Failure<GoogleIdentity>(UserErrors.GoogleUnavailable);
        }
    }

    // Besides InvalidJwtException (bad signature, audience, issuer, expiry), a credential that is
    // not even a JWT makes the library throw while decoding it. All of them are the caller's
    // fault (401), never a reason to retry.
    private static bool IsMalformedToken(Exception exception) =>
        exception is InvalidJwtException or FormatException or ArgumentException or Newtonsoft.Json.JsonException;

    private static Result<GoogleIdentity> ValidateDevCredential(string email)
    {
        if (!email.Contains('@', StringComparison.Ordinal) || email.Length > 320)
        {
            return Result.Failure<GoogleIdentity>(UserErrors.InvalidGoogleToken);
        }

        string normalized = EmailAddress.Normalize(email);

        return new GoogleIdentity($"dev|{normalized}", normalized, EmailVerified: true, normalized.Split('@')[0], PictureUrl: null);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Rejected Google ID token: {Reason}")]
    private static partial void LogInvalidToken(ILogger logger, string reason);

    [LoggerMessage(Level = LogLevel.Error, Message = "Google's signing keys could not be downloaded")]
    private static partial void LogGoogleUnavailable(ILogger logger, Exception exception);
}
