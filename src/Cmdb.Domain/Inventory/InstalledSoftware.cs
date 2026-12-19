using Cmdb.Domain.Catalog;
using Cmdb.Domain.Common;

namespace Cmdb.Domain.Inventory;

/// <summary>
/// A product from the product catalogue installed on a virtual machine, at a specific version.
/// Part of the <see cref="VirtualMachine"/> aggregate.
/// </summary>
public sealed class InstalledSoftware : Entity<InstalledSoftwareId>
{
    public const int InstallPathMaxLength = 400;

    internal InstalledSoftware(InstalledSoftwareId id, SoftwareInstallation installation)
        : base(id) => Apply(installation);

    // For the persistence layer.
    private InstalledSoftware()
        : base(default)
    {
    }

    public ProductCatalogEntryId ProductId { get; private set; }

    public ComponentVersion Version { get; private set; } = null!;

    public string? InstallPath { get; private set; }

    internal static SoftwareInstallation Validate(SoftwareInstallation installation)
    {
        ArgumentNullException.ThrowIfNull(installation);
        ArgumentNullException.ThrowIfNull(installation.Version);
        return installation with
        {
            ProductId = Guard.Reference(installation.ProductId, "Product"),
            InstallPath = Guard.Optional(installation.InstallPath, InstallPathMaxLength, "Install path"),
        };
    }

    internal bool IsSameAs(SoftwareInstallation installation) =>
        ProductId == installation.ProductId && Version.Equals(installation.Version);

    internal void Apply(SoftwareInstallation installation)
    {
        ProductId = installation.ProductId;
        Version = installation.Version;
        InstallPath = installation.InstallPath;
    }
}
