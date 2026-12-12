using Evidentia.Common.Application.Authentication;
using Evidentia.Common.Application.Clock;
using Evidentia.Common.Application.Messaging;
using Evidentia.Common.Domain;
using Evidentia.Modules.Identity.Application.Abstractions.Authentication;
using Evidentia.Modules.Identity.Application.Abstractions.Data;
using Evidentia.Modules.Identity.Domain.Users;

namespace Evidentia.Modules.Identity.Application.Users.SignInWithGoogle;

// Anyone with a Google account and a verified email may sign in; the first sign-in creates the
// user. The endpoint turns the result into the session cookie.
public sealed class SignInWithGoogleCommandHandler(
    IGoogleTokenValidator googleTokenValidator,
    ITeamMembership teamMembership,
    IUserRepository userRepository,
    IIdentityUnitOfWork unitOfWork,
    IDateTimeProvider dateTimeProvider)
    : ICommandHandler<SignInWithGoogleCommand, SignedInUserResponse>
{
    public async Task<Result<SignedInUserResponse>> Handle(SignInWithGoogleCommand command, CancellationToken cancellationToken)
    {
        Result<GoogleIdentity> validation = await googleTokenValidator.ValidateAsync(command.Credential, cancellationToken);

        if (validation.IsFailure)
        {
            return Result.Failure<SignedInUserResponse>(validation.Error);
        }

        GoogleIdentity identity = validation.Value;

        if (!identity.EmailVerified)
        {
            return Result.Failure<SignedInUserResponse>(UserErrors.EmailNotVerified);
        }

        UserRole role = teamMembership.IsTeamMember(identity.Email) ? UserRole.Team : UserRole.Client;
        DateTime utcNow = dateTimeProvider.UtcNow;

        User? user = await userRepository.GetByGoogleSubjectAsync(identity.Subject, cancellationToken);

        if (user is null)
        {
            user = User.Create(identity.Subject, identity.Email, identity.Name, identity.PictureUrl, role, utcNow);
            userRepository.Insert(user);
        }
        else
        {
            user.RecordSignIn(identity.Email, identity.Name, identity.PictureUrl, role, utcNow);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return new SignedInUserResponse(
            user.Id,
            user.Email,
            user.Name,
            user.PictureUrl,
            role == UserRole.Team ? Roles.Team : Roles.Client);
    }
}
