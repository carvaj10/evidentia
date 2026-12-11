namespace Evidentia.Modules.Identity.Application.Users.GetCurrentUser;

// Role: the effective one for this request ("team" or "client").
public sealed record CurrentUserResponse(Guid Id, string Email, string Name, Uri? PictureUrl, string Role);
