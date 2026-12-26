using Cmdb.Domain.Catalog;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Cmdb.Infrastructure.Persistence.Configurations;

internal sealed class TeamConfiguration : IEntityTypeConfiguration<Team>
{
    public void Configure(EntityTypeBuilder<Team> builder)
    {
        builder.ToTable("Teams");
        builder.HasKey(t => t.Id);
        builder.Property(t => t.Id).HasConversion(Converters.TeamId).ValueGeneratedNever();

        builder.Property(t => t.Name).HasConversion(Converters.TeamName, Converters.TeamNameComparer).HasMaxLength(TeamName.MaxLength).IsRequired();
        builder.Property<string>(CmdbDbContext.NormalizedName).HasMaxLength(TeamName.MaxLength).IsRequired();
        builder.HasIndex(CmdbDbContext.NormalizedName).IsUnique();

        builder.Property(t => t.Description).HasMaxLength(Team.DescriptionMaxLength);
    }
}
