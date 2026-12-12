using Evidentia.Modules.Cases.Domain.Cases;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Evidentia.Modules.Cases.Infrastructure.Cases;

internal sealed class CaseMemberConfiguration : IEntityTypeConfiguration<CaseMember>
{
    public void Configure(EntityTypeBuilder<CaseMember> builder)
    {
        builder.ToTable("case_members");

        builder.HasKey(m => m.Id);

        // The id is created in the domain (UUID v7). Without this, EF would take a member added
        // to a loaded case for an existing row (key already set) and try an UPDATE.
        builder.Property(m => m.Id).ValueGeneratedNever();

        builder.Property(m => m.Email).HasMaxLength(320).IsRequired();

        // One invitation per email and case; the email index serves the access checks.
        builder.HasIndex(m => new { m.CaseId, m.Email }).IsUnique();
        builder.HasIndex(m => m.Email);
    }
}
