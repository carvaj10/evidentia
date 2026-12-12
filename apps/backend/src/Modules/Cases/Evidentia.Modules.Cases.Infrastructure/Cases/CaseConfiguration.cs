using Evidentia.Modules.Cases.Domain.Cases;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Evidentia.Modules.Cases.Infrastructure.Cases;

internal sealed class CaseConfiguration : IEntityTypeConfiguration<Case>
{
    public void Configure(EntityTypeBuilder<Case> builder)
    {
        builder.ToTable("cases");

        builder.HasKey(c => c.Id);

        builder.Property(c => c.OwnerId).IsRequired();
        builder.HasIndex(c => c.OwnerId);

        builder.Property(c => c.OwnerEmail).HasMaxLength(320).IsRequired();

        builder.Property(c => c.Title).HasMaxLength(Case.TitleMaxLength).IsRequired();

        builder.Property(c => c.Description).HasMaxLength(Case.DescriptionMaxLength);

        builder.HasMany(c => c.Members)
            .WithOne()
            .HasForeignKey(m => m.CaseId)
            .OnDelete(DeleteBehavior.Cascade);

        // Members is a read-only copy of the private list: EF reads and writes the field.
        builder.Navigation(c => c.Members)
            .HasField("_members")
            .UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
