using Cmdb.Domain.Inventory;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Cmdb.Infrastructure.Persistence.Configurations;

internal sealed class SoftwareComponentConfiguration : IEntityTypeConfiguration<SoftwareComponent>
{
    public void Configure(EntityTypeBuilder<SoftwareComponent> builder)
    {
        builder.ToTable("SoftwareComponents");
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id).HasConversion(Converters.SoftwareComponentId).ValueGeneratedNever();
        builder.Property<VirtualMachineId>("VirtualMachineId").HasConversion(Converters.VirtualMachineId);

        builder.Property(c => c.Name).HasMaxLength(SoftwareComponent.NameMaxLength).IsRequired();
        builder.Property(c => c.Vendor).HasMaxLength(SoftwareComponent.VendorMaxLength);
        builder.Property(c => c.Version).HasConversion(Converters.ComponentVersion, Converters.ComponentVersionComparer).HasMaxLength(ComponentVersion.MaxLength).IsRequired();
        builder.Property(c => c.Type).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(c => c.InstallPath).HasMaxLength(SoftwareComponent.InstallPathMaxLength);

        // Supports "which servers run X" searches.
        builder.HasIndex(c => c.Name);
    }
}
