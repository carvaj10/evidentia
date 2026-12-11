using Evidentia.Common.Application.Data;

namespace Evidentia.Modules.Analyses.Application.Abstractions.Data;

// Unit of work of the Analyses module, implemented by AnalysesDbContext. Handlers inject this
// marker, never Common's IUnitOfWork (see .claude/rules/infrastructure.md).
public interface IAnalysesUnitOfWork : IUnitOfWork;
