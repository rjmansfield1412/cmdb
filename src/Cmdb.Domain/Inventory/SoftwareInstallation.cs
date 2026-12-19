using Cmdb.Domain.Catalog;

namespace Cmdb.Domain.Inventory;

/// <summary>What is installed on a VM: a catalogue product, its version and where it lives.</summary>
public sealed record SoftwareInstallation(ProductCatalogEntryId ProductId, ComponentVersion Version, string? InstallPath);
