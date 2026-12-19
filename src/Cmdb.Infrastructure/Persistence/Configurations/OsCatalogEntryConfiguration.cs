using Cmdb.Domain.Catalog;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Cmdb.Infrastructure.Persistence.Configurations;

internal sealed class OsCatalogEntryConfiguration : IEntityTypeConfiguration<OsCatalogEntry>
{
    public void Configure(EntityTypeBuilder<OsCatalogEntry> builder)
    {
        builder.ToTable("OsCatalog");
        builder.HasKey(o => o.Id);
        builder.Property(o => o.Id).HasConversion(Converters.OsCatalogEntryId).ValueGeneratedNever();

        builder.Property(o => o.Family).HasConversion<string>().HasMaxLength(16).IsRequired();
        builder.Property(o => o.Vendor).HasMaxLength(OsCatalogEntry.VendorMaxLength).IsRequired();
        builder.Property(o => o.Name).HasMaxLength(OsCatalogEntry.NameMaxLength).IsRequired();
        builder.Property(o => o.Edition).HasMaxLength(OsCatalogEntry.EditionMaxLength);
        builder.Property(o => o.MajorVersion).HasMaxLength(OsCatalogEntry.VersionMaxLength).IsRequired();
        builder.Property(o => o.MinorVersion).HasMaxLength(OsCatalogEntry.VersionMaxLength);
        builder.Property(o => o.EolDate);

        builder.Ignore(o => o.UniqueKey);
        builder.Ignore(o => o.DisplayName);
        builder.Property<string>(CmdbDbContext.NormalizedKey).HasMaxLength(500).IsRequired();
        builder.HasIndex(CmdbDbContext.NormalizedKey).IsUnique();
    }
}
