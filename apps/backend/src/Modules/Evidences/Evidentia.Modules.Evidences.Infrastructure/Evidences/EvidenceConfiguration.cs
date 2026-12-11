using Evidentia.Modules.Evidences.Domain.Evidences;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Evidentia.Modules.Evidences.Infrastructure.Evidences;

internal sealed class EvidenceConfiguration : IEntityTypeConfiguration<Evidence>
{
    public void Configure(EntityTypeBuilder<Evidence> builder)
    {
        builder.ToTable("evidences");

        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).ValueGeneratedNever();

        // CaseId comes from the Cases module: no foreign key. The same content twice in one case
        // is refused (Evidences.Duplicate), and this index also serves the case's list.
        builder.HasIndex(e => new { e.CaseId, e.Sha256 }).IsUnique();

        builder.Property(e => e.FileName).HasMaxLength(Evidence.FileNameMaxLength).IsRequired();
        builder.Property(e => e.ContentType).HasMaxLength(100).IsRequired();
        builder.Property(e => e.Sha256).HasMaxLength(64).IsRequired();
        builder.Property(e => e.StoragePath).HasMaxLength(500).IsRequired();
        builder.Property(e => e.FailureCode).HasMaxLength(100);

        // Two background runs on the same evidence (a message delivered again while the first run
        // still works): the later save fails instead of silently overwriting. PostgreSQL's xmin
        // system column, so the migration adds nothing.
        builder.Property<uint>("Version")
            .HasColumnName("xmin")
            .HasColumnType("xid")
            .IsRowVersion();

        builder.OwnsMany(e => e.Pages, pages =>
        {
            pages.ToTable("evidence_pages");
            pages.WithOwner().HasForeignKey("EvidenceId");
            pages.HasKey("EvidenceId", nameof(EvidencePage.Number));

            // Set by the domain: a page added to a loaded evidence must be an INSERT.
            pages.Property(p => p.Number).ValueGeneratedNever();
            pages.Property(p => p.Text).IsRequired();
        });

        // Pages is a read-only copy of the private list: EF reads and writes the field.
        builder.Navigation(e => e.Pages)
            .HasField("_pages")
            .UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
