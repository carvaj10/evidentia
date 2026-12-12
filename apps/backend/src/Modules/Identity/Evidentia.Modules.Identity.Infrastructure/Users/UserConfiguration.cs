using Evidentia.Modules.Identity.Domain.Users;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Evidentia.Modules.Identity.Infrastructure.Users;

internal sealed class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> builder)
    {
        builder.ToTable("users");

        builder.HasKey(u => u.Id);

        builder.Property(u => u.GoogleSubject).HasMaxLength(255).IsRequired();
        builder.HasIndex(u => u.GoogleSubject).IsUnique();

        // Not unique: Google identifies the account by "sub", and an email can move between
        // accounts. Indexed for the case-invitation lookups.
        builder.Property(u => u.Email).HasMaxLength(320).IsRequired();
        builder.HasIndex(u => u.Email);

        builder.Property(u => u.Name).HasMaxLength(User.NameMaxLength).IsRequired();

        builder.Property(u => u.PictureUrl).HasMaxLength(2048);
    }
}
