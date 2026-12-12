using Evidentia.Modules.Analyses.Application.Abstractions.Data;
using Evidentia.Modules.Analyses.Domain.Analyses;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Evidentia.Modules.Analyses.Infrastructure.Analyses;

internal sealed class AnalysisConfiguration : IEntityTypeConfiguration<Analysis>
{
    public void Configure(EntityTypeBuilder<Analysis> builder)
    {
        builder.ToTable("analyses");

        builder.HasKey(a => a.Id);
        builder.Property(a => a.Id).ValueGeneratedNever();

        // CaseId and EvidenceId come from other modules: no foreign keys.
        builder.HasIndex(a => new { a.CaseId, a.Scope });

        // One document analysis per evidence: a later run skips the analyzed ones.
        builder.HasIndex(a => a.EvidenceId).IsUnique().HasFilter("scope = 'document'");

        // One case analysis per agent in a run.
        builder.HasIndex(a => new { a.RunId, a.Agent }).IsUnique().HasFilter("scope = 'case'");

        // Read whole, never queried inside: jsonb in the contract's shape (AnalysisJson).
        Json(builder.Property(a => a.Findings));
        Json(builder.Property(a => a.Contradictions));
        Json(builder.Property(a => a.Timeline));
        Json(builder.Property(a => a.Gaps));
    }

    // An analysis never changes its content after it is written (only Stale), so comparing the
    // list instances is enough for change tracking.
    private static void Json<T>(PropertyBuilder<IReadOnlyList<T>> property)
    {
        property
            .HasColumnType("jsonb")
            .IsRequired()
            .HasConversion(
                value => AnalysisJson.Serialize(value),
                json => AnalysisJson.Deserialize<List<T>>(json),
                new ValueComparer<IReadOnlyList<T>>(
                    (left, right) => ReferenceEquals(left, right),
                    value => value.GetHashCode(),
                    value => value));
    }
}
