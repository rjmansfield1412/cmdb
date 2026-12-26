using Cmdb.Domain.Audit;
using Cmdb.Domain.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Cmdb.Infrastructure.Persistence.Configurations;

internal sealed class AuditEntryConfiguration : IEntityTypeConfiguration<AuditEntry>
{
    public void Configure(EntityTypeBuilder<AuditEntry> builder)
    {
        builder.ToTable("AuditLog");
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).HasConversion(Converters.AuditEntryId).ValueGeneratedNever();

        builder.Property(e => e.At).IsRequired();
        builder.Property(e => e.UserId).HasConversion(Converters.UserId).IsRequired();
        builder.HasOne<User>().WithMany().HasForeignKey(e => e.UserId).IsRequired().OnDelete(DeleteBehavior.Restrict);
        builder.Property(e => e.IsVerified).IsRequired();
        builder.Property(e => e.Action).HasConversion<string>().HasMaxLength(16).IsRequired();
        builder.Property(e => e.ItemType).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(e => e.ItemId).IsRequired();
        builder.Property(e => e.ItemName).HasMaxLength(AuditEntry.ItemNameMaxLength).IsRequired();
        builder.Property(e => e.Summary).HasMaxLength(AuditEntry.SummaryMaxLength).IsRequired();

        // No foreign key to VirtualMachines: entries outlive the VM they describe.
        builder.Property(e => e.VirtualMachineId);

        builder.HasIndex(e => e.At);
        builder.HasIndex(e => e.UserId);
        builder.HasIndex(e => e.VirtualMachineId);
        builder.HasIndex(e => e.ItemId);
    }
}
