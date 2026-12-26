using Cmdb.Domain.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Cmdb.Infrastructure.Persistence.Configurations;

internal sealed class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> builder)
    {
        builder.ToTable("Users");
        builder.HasKey(u => u.Id);
        builder.Property(u => u.Id).HasConversion(Converters.UserId).ValueGeneratedNever();

        builder.Property(u => u.Username).HasConversion(Converters.Username, Converters.UsernameComparer).HasMaxLength(Username.MaxLength).IsRequired();

        // Null for single sign-on users, whose usernames may repeat; unique indexes ignore nulls.
        builder.Property<string?>(CmdbDbContext.NormalizedName).HasMaxLength(Username.MaxLength);
        builder.HasIndex(CmdbDbContext.NormalizedName).IsUnique();

        builder.Property(u => u.DisplayName).HasMaxLength(User.DisplayNameMaxLength).IsRequired();

        builder.OwnsOne(u => u.ExternalIdentity, identity =>
        {
            identity.Property(i => i.Issuer).HasColumnName("ExternalIssuer").HasMaxLength(ExternalIdentity.IssuerMaxLength).IsRequired();
            identity.Property(i => i.Subject).HasColumnName("ExternalSubject").HasMaxLength(ExternalIdentity.SubjectMaxLength).IsRequired();
            identity.HasIndex(i => new { i.Issuer, i.Subject }).IsUnique();
        });
    }
}
