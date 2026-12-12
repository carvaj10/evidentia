using Evidentia.Common.Application.Data;

namespace Evidentia.Modules.Reports.Application.Abstractions.Data;

// Unit of work of the Reports module, implemented by ReportsDbContext. Handlers inject this
// marker, never Common's IUnitOfWork (see .claude/rules/infrastructure.md).
public interface IReportsUnitOfWork : IUnitOfWork;
