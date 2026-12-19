using Cmdb.Domain.Catalog;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Cmdb.Infrastructure.Persistence.Configurations;

internal sealed class ProductCatalogEntryConfiguration : IEntityTypeConfiguration<ProductCatalogEntry>
{
    public void Configure(EntityTypeBuilder<ProductCatalogEntry> builder)
    {
        builder.ToTable("ProductCatalog");
        builder.HasKey(p => p.Id);
        builder.Property(p => p.Id).HasConversion(Converters.ProductCatalogEntryId).ValueGeneratedNever();

        builder.Property(p => p.Vendor).HasMaxLength(ProductCatalogEntry.VendorMaxLength);
        builder.Property(p => p.Name).HasMaxLength(ProductCatalogEntry.NameMaxLength).IsRequired();
        builder.Property(p => p.Type).HasConversion<string>().HasMaxLength(16).IsRequired();

        builder.Ignore(p => p.UniqueKey);
        builder.Property<string>(CmdbDbContext.NormalizedKey).HasMaxLength(320).IsRequired();
        builder.HasIndex(CmdbDbContext.NormalizedKey).IsUnique();
        builder.HasIndex(p => p.Name);
    }
}
