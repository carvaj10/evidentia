namespace Evidentia.Modules.Identity.Domain.Users;

public interface IUserRepository
{
    Task<User?> GetByGoogleSubjectAsync(string googleSubject, CancellationToken cancellationToken = default);

    void Insert(User user);
}
