namespace Evidentia.Modules.Identity.Application.Users.SignInWithGoogle;

// Role: "team" or "client" (Common.Application.Authentication.Roles).
public sealed record SignedInUserResponse(Guid Id, string Email, string Name, Uri? PictureUrl, string Role);
