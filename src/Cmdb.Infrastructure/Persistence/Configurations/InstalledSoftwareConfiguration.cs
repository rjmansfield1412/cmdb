using Cmdb.Domain.Catalog;
using Cmdb.Domain.Inventory;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Cmdb.Infrastructure.Persistence.Configurations;

internal sealed class InstalledSoftwareConfiguration : IEntityTypeConfiguration<InstalledSoftware>
{
    public void Configure(EntityTypeBuilder<InstalledSoftware> builder)
    {
        builder.ToTable("InstalledSoftware");
        builder.HasKey(s => s.Id);
        builder.Property(s => s.Id).HasConversion(Converters.InstalledSoftwareId).ValueGeneratedNever();
        builder.Property<VirtualMachineId>("VirtualMachineId").HasConversion(Converters.VirtualMachineId);

        builder.Property(s => s.ProductId).HasConversion(Converters.ProductCatalogEntryId).IsRequired();
        builder.HasOne<ProductCatalogEntry>().WithMany().HasForeignKey(s => s.ProductId).IsRequired().OnDelete(DeleteBehavior.Restrict);

        builder.Property(s => s.Version).HasConversion(Converters.ComponentVersion, Converters.ComponentVersionComparer).HasMaxLength(ComponentVersion.MaxLength).IsRequired();
        builder.Property<string>(CmdbDbContext.NormalizedVersion).HasMaxLength(ComponentVersion.MaxLength).IsRequired();
        builder.Property(s => s.InstallPath).HasMaxLength(InstalledSoftware.InstallPathMaxLength);

        // Same product at the same version only once per VM (backs up the aggregate's rule).
        builder.HasIndex("VirtualMachineId", nameof(InstalledSoftware.ProductId), CmdbDbContext.NormalizedVersion).IsUnique();
        // Supports "which servers run product X" searches.
        builder.HasIndex(s => s.ProductId);
    }
}
