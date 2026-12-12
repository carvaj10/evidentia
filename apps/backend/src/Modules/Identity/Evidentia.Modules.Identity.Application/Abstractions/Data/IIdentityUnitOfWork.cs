using Evidentia.Common.Application.Data;

namespace Evidentia.Modules.Identity.Application.Abstractions.Data;

// Unit of work of the Identity module, implemented by IdentityDbContext. Handlers inject this
// marker, never Common's IUnitOfWork (see .claude/rules/infrastructure.md).
public interface IIdentityUnitOfWork : IUnitOfWork;
