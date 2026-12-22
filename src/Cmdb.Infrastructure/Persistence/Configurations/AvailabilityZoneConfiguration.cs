using Cmdb.Domain.Inventory;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Cmdb.Infrastructure.Persistence.Configurations;

internal sealed class AvailabilityZoneConfiguration : IEntityTypeConfiguration<AvailabilityZone>
{
    public void Configure(EntityTypeBuilder<AvailabilityZone> builder)
    {
        builder.ToTable("AvailabilityZones");
        builder.HasKey(z => z.Id);
        builder.Property(z => z.Id).HasConversion(Converters.AvailabilityZoneId).ValueGeneratedNever();

        builder.Property(z => z.Name).HasConversion(Converters.AvailabilityZoneName, Converters.AvailabilityZoneNameComparer).HasMaxLength(AvailabilityZoneName.MaxLength).IsRequired();
        builder.Property<string>(CmdbDbContext.NormalizedName).HasMaxLength(AvailabilityZoneName.MaxLength).IsRequired();
        builder.HasIndex(CmdbDbContext.NormalizedName).IsUnique();

        builder.Property(z => z.ExternalDomain).HasConversion((ValueConverter)Converters.ExternalDomain).HasMaxLength(ExternalDomain.MaxLength);
        builder.HasIndex(z => z.ExternalDomain).IsUnique();

        builder.Property(z => z.Description).HasMaxLength(AvailabilityZone.DescriptionMaxLength);
    }
}
