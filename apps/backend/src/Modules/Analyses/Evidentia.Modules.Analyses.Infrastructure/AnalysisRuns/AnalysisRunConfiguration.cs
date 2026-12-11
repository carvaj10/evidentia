using Evidentia.Modules.Analyses.Domain.AnalysisRuns;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Evidentia.Modules.Analyses.Infrastructure.AnalysisRuns;

internal sealed class AnalysisRunConfiguration : IEntityTypeConfiguration<AnalysisRun>
{
    public void Configure(EntityTypeBuilder<AnalysisRun> builder)
    {
        builder.ToTable("analysis_runs");

        builder.HasKey(r => r.Id);
        builder.Property(r => r.Id).ValueGeneratedNever();

        // One active run per case, even if "Analyze" is pressed twice at the same instant.
        builder.HasIndex(r => r.CaseId).IsUnique().HasFilter("status IN ('queued', 'running')");

        // The latest run of a case.
        builder.HasIndex(r => new { r.CaseId, r.CreatedAt });

        builder.Property(r => r.FailureCode).HasMaxLength(100);

        // The background run and a request that abandons it may touch the same row: the later
        // save fails instead of overwriting. PostgreSQL's xmin system column.
        builder.Property<uint>("Version")
            .HasColumnName("xmin")
            .HasColumnType("xid")
            .IsRowVersion();
    }
}
