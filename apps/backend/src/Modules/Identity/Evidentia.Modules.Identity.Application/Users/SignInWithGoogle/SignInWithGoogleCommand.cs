using Evidentia.Common.Application.Messaging;

namespace Evidentia.Modules.Identity.Application.Users.SignInWithGoogle;

public sealed record SignInWithGoogleCommand(string Credential) : ICommand<SignedInUserResponse>;
