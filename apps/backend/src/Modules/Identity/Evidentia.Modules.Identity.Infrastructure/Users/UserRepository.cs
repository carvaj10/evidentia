using Evidentia.Modules.Identity.Domain.Users;
using Evidentia.Modules.Identity.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;

namespace Evidentia.Modules.Identity.Infrastructure.Users;

internal sealed class UserRepository(IdentityDbContext context) : IUserRepository
{
    public Task<User?> GetByGoogleSubjectAsync(string googleSubject, CancellationToken cancellationToken = default) =>
        context.Users.SingleOrDefaultAsync(u => u.GoogleSubject == googleSubject, cancellationToken);

    public void Insert(User user) => context.Users.Add(user);
}
