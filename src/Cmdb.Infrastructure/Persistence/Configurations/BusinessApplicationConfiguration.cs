using Cmdb.Domain.Catalog;
using Cmdb.Domain.Inventory;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Cmdb.Infrastructure.Persistence.Configurations;

/// <summary>Names of the shadow foreign keys inside the application aggregate.</summary>
internal static class ApplicationKeys
{
    public const string ApplicationId = "ApplicationId";
    public const string ComponentId = "ComponentId";
}

internal sealed class BusinessApplicationConfiguration : IEntityTypeConfiguration<BusinessApplication>
{
    public void Configure(EntityTypeBuilder<BusinessApplication> builder)
    {
        builder.ToTable("Applications");
        builder.HasKey(a => a.Id);
        builder.Property(a => a.Id).HasConversion(Converters.BusinessApplicationId).ValueGeneratedNever();

        builder.Property(a => a.Name).HasConversion(Converters.ApplicationName, Converters.ApplicationNameComparer).HasMaxLength(ApplicationName.MaxLength).IsRequired();
        builder.Property<string>(CmdbDbContext.NormalizedName).HasMaxLength(ApplicationName.MaxLength).IsRequired();
        builder.HasIndex(nameof(BusinessApplication.AvailabilityZoneId), CmdbDbContext.NormalizedName).IsUnique();

        builder.Property(a => a.AvailabilityZoneId).HasConversion(Converters.AvailabilityZoneId).IsRequired();
        builder.HasOne<AvailabilityZone>().WithMany().HasForeignKey(a => a.AvailabilityZoneId).IsRequired().OnDelete(DeleteBehavior.Restrict);

        builder.Property(a => a.OwnerId).HasConversion(Converters.TeamId);
        builder.HasOne<Team>().WithMany().HasForeignKey(a => a.OwnerId).OnDelete(DeleteBehavior.Restrict);
        builder.Property(a => a.Description).HasMaxLength(BusinessApplication.DescriptionMaxLength);
        builder.Ignore(a => a.NeedsReview);
        builder.Property<long>(CmdbDbContext.Version).IsConcurrencyToken();

        builder.HasMany(a => a.Components).WithOne().HasForeignKey(ApplicationKeys.ApplicationId).IsRequired().OnDelete(DeleteBehavior.Cascade);
        builder.HasMany(a => a.Dependencies).WithOne().HasForeignKey(ApplicationKeys.ApplicationId).IsRequired().OnDelete(DeleteBehavior.Cascade);
        builder.HasMany(a => a.ReviewReasons).WithOne().HasForeignKey(ApplicationKeys.ApplicationId).IsRequired().OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(a => a.Components).HasField("_components").UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.Navigation(a => a.Dependencies).HasField("_dependencies").UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.Navigation(a => a.ReviewReasons).HasField("_reviewReasons").UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

internal sealed class ApplicationComponentConfiguration : IEntityTypeConfiguration<ApplicationComponent>
{
    public void Configure(EntityTypeBuilder<ApplicationComponent> builder)
    {
        builder.ToTable("ApplicationComponents");
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id).HasConversion(Converters.ApplicationComponentId).ValueGeneratedNever();
        builder.Property<BusinessApplicationId>(ApplicationKeys.ApplicationId).HasConversion(Converters.BusinessApplicationId);

        builder.Property(c => c.Name).HasMaxLength(ApplicationComponent.NameMaxLength).IsRequired();
        builder.Ignore(c => c.NormalizedName);
        builder.Property<string>(CmdbDbContext.NormalizedComponentName).HasColumnName("NormalizedName").HasMaxLength(ApplicationComponent.NameMaxLength).IsRequired();
        builder.HasIndex(ApplicationKeys.ApplicationId, CmdbDbContext.NormalizedComponentName).IsUnique();

        builder.Property(c => c.Type).HasConversion<string>().HasMaxLength(16).IsRequired();
        builder.Property(c => c.ProductId).HasConversion(Converters.ProductCatalogEntryId);
        builder.HasOne<ProductCatalogEntry>().WithMany().HasForeignKey(c => c.ProductId).OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(c => c.Placements).WithOne().HasForeignKey(ApplicationKeys.ComponentId).IsRequired().OnDelete(DeleteBehavior.Cascade);
        builder.HasMany(c => c.Endpoints).WithOne().HasForeignKey(ApplicationKeys.ComponentId).IsRequired().OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(c => c.Placements).HasField("_placements").UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.Navigation(c => c.Endpoints).HasField("_endpoints").UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

internal sealed class PlacementConfiguration : IEntityTypeConfiguration<Placement>
{
    public void Configure(EntityTypeBuilder<Placement> builder)
    {
        builder.ToTable("Placements");
        builder.HasKey(p => p.Id);
        builder.Property(p => p.Id).HasConversion(Converters.PlacementId).ValueGeneratedNever();
        builder.Property<ApplicationComponentId>(ApplicationKeys.ComponentId).HasConversion(Converters.ApplicationComponentId);

        // Restrict, so a placement made while its VM or software is being deleted is refused rather than left dangling.
        builder.Property(p => p.VirtualMachineId).HasConversion(Converters.VirtualMachineId).IsRequired();
        builder.HasOne<VirtualMachine>().WithMany().HasForeignKey(p => p.VirtualMachineId).IsRequired().OnDelete(DeleteBehavior.Restrict);
        builder.Property(p => p.InstalledSoftwareId).HasConversion(Converters.InstalledSoftwareId);
        builder.HasOne<InstalledSoftware>().WithMany().HasForeignKey(p => p.InstalledSoftwareId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(ApplicationKeys.ComponentId, nameof(Placement.VirtualMachineId)).IsUnique();
    }
}

internal sealed class EndpointConfiguration : IEntityTypeConfiguration<Endpoint>
{
    public void Configure(EntityTypeBuilder<Endpoint> builder)
    {
        builder.ToTable("Endpoints");
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).HasConversion(Converters.EndpointId).ValueGeneratedNever();
        builder.Property<ApplicationComponentId>(ApplicationKeys.ComponentId).HasConversion(Converters.ApplicationComponentId);

        builder.Property(e => e.Url).HasConversion(Converters.EndpointUrl).HasMaxLength(EndpointUrl.MaxLength).IsRequired();
        builder.Property(e => e.Exposure).HasConversion<string>().HasMaxLength(16).IsRequired();
        builder.Property(e => e.Environment).HasConversion<string>().HasMaxLength(16).IsRequired();
        builder.Property(e => e.SiteName).HasMaxLength(Endpoint.SiteNameMaxLength);

        // Upper-case copy for searching. Not unique: paths are case-sensitive.
        builder.Property<string>(CmdbDbContext.NormalizedUrl).HasMaxLength(EndpointUrl.MaxLength).IsRequired();

        // A URL is unique within its zone, and an External one everywhere. The second index is on a column that is
        // empty for Internal URLs, which works on every provider, unlike a filtered index. Stamped on save.
        builder.Property<AvailabilityZoneId>(CmdbDbContext.EndpointZoneId).HasConversion(Converters.AvailabilityZoneId).IsRequired();
        builder.HasIndex(CmdbDbContext.EndpointZoneId, nameof(Endpoint.Url)).IsUnique();
        builder.Property<string?>(CmdbDbContext.ExternalUrl).HasMaxLength(EndpointUrl.MaxLength);
        builder.HasIndex(CmdbDbContext.ExternalUrl).IsUnique();
    }
}

internal sealed class ApplicationDependencyConfiguration : IEntityTypeConfiguration<ApplicationDependency>
{
    public void Configure(EntityTypeBuilder<ApplicationDependency> builder)
    {
        builder.ToTable("ApplicationDependencies");
        builder.Property<BusinessApplicationId>(ApplicationKeys.ApplicationId).HasConversion(Converters.BusinessApplicationId).ValueGeneratedNever();
        builder.Property(d => d.DependsOnId).HasConversion(Converters.BusinessApplicationId).ValueGeneratedNever();
        builder.HasKey(ApplicationKeys.ApplicationId, nameof(ApplicationDependency.DependsOnId));
        builder.HasOne<BusinessApplication>().WithMany().HasForeignKey(d => d.DependsOnId).IsRequired().OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class ReviewReasonConfiguration : IEntityTypeConfiguration<ReviewReason>
{
    public void Configure(EntityTypeBuilder<ReviewReason> builder)
    {
        builder.ToTable("ReviewReasons");
        builder.HasKey(r => r.Id);
        builder.Property(r => r.Id).HasConversion(Converters.ReviewReasonId).ValueGeneratedNever();
        builder.Property<BusinessApplicationId>(ApplicationKeys.ApplicationId).HasConversion(Converters.BusinessApplicationId);
        builder.Property(r => r.At).IsRequired();
        builder.Property(r => r.By).HasMaxLength(ReviewReason.ByMaxLength).IsRequired();
        builder.Property(r => r.What).HasMaxLength(ReviewReason.WhatMaxLength).IsRequired();
    }
}
