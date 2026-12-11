using Evidentia.Common.Application.Messaging;

namespace Evidentia.Modules.Identity.Application.Users.GetCurrentUser;

public sealed record GetCurrentUserQuery : IQuery<CurrentUserResponse>;
