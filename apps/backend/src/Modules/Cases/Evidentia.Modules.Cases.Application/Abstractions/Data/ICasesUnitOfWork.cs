using Evidentia.Common.Application.Data;

namespace Evidentia.Modules.Cases.Application.Abstractions.Data;

// Unit of work of the Cases module, implemented by CasesDbContext. Handlers inject this
// marker, never Common's IUnitOfWork (see .claude/rules/infrastructure.md).
public interface ICasesUnitOfWork : IUnitOfWork;
