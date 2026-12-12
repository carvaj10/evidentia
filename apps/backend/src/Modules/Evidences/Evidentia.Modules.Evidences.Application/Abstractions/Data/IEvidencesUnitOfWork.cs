using Evidentia.Common.Application.Data;

namespace Evidentia.Modules.Evidences.Application.Abstractions.Data;

// Unit of work of the Evidences module, implemented by EvidencesDbContext. Handlers inject this
// marker, never Common's IUnitOfWork (see .claude/rules/infrastructure.md).
public interface IEvidencesUnitOfWork : IUnitOfWork;
