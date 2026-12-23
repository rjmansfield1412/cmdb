using Cmdb.Domain.Catalog;
using Cmdb.Domain.Inventory;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Cmdb.Infrastructure.Persistence.Configurations;

internal sealed class VirtualMachineConfiguration : IEntityTypeConfiguration<VirtualMachine>
{
    public void Configure(EntityTypeBuilder<VirtualMachine> builder)
    {
        builder.ToTable("VirtualMachines");
        builder.HasKey(v => v.Id);
        builder.Property(v => v.Id).HasConversion(Converters.VirtualMachineId).ValueGeneratedNever();

        builder.Property(v => v.Name).HasConversion(Converters.MachineName, Converters.MachineNameComparer).HasMaxLength(MachineName.MaxLength).IsRequired();
        builder.Property<string>(CmdbDbContext.NormalizedName).HasMaxLength(MachineName.MaxLength).IsRequired();
        builder.HasIndex(CmdbDbContext.NormalizedName).IsUnique();

        builder.Property(v => v.AvailabilityZoneId).HasConversion(Converters.AvailabilityZoneId).IsRequired();
        builder.HasOne<AvailabilityZone>().WithMany().HasForeignKey(v => v.AvailabilityZoneId).IsRequired().OnDelete(DeleteBehavior.Restrict);

        builder.Property(v => v.Environment).HasConversion<string>().HasMaxLength(16).IsRequired();

        builder.Property(v => v.OperatingSystemId).HasConversion(Converters.OsCatalogEntryId).IsRequired();
        builder.HasOne<OsCatalogEntry>().WithMany().HasForeignKey(v => v.OperatingSystemId).IsRequired().OnDelete(DeleteBehavior.Restrict);
        builder.Property(v => v.OperatingSystemBuild).HasMaxLength(VirtualMachine.BuildMaxLength);

        builder.Property(v => v.OwnerId).HasConversion(Converters.TeamId);
        builder.HasOne<Team>().WithMany().HasForeignKey(v => v.OwnerId).OnDelete(DeleteBehavior.Restrict);
        builder.Property(v => v.Description).HasMaxLength(VirtualMachine.DescriptionMaxLength);

        builder.Ignore(v => v.ReferencedProducts);
        builder.HasMany(v => v.InstalledSoftware)
            .WithOne()
            .HasForeignKey("VirtualMachineId")
            .IsRequired()
            .OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(v => v.InstalledSoftware).HasField("_installedSoftware").UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
