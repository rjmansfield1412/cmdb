using Cmdb.Domain.Common;

namespace Cmdb.Domain.Catalog;

/// <summary>
/// One operating system release that VMs can run, maintained by administrators.
/// Aggregate root of the Catalog context. Unique by vendor, name, edition, major and minor version, ignoring case.
/// </summary>
public sealed class OsCatalogEntry : AggregateRoot<OsCatalogEntryId>
{
    public const int VendorMaxLength = 100;
    public const int NameMaxLength = 150;
    public const int EditionMaxLength = 100;
    public const int VersionMaxLength = 32;

    private OsCatalogEntry(OsCatalogEntryId id)
        : base(id)
    {
    }

    public OsFamily Family { get; private set; }

    public string Vendor { get; private set; } = string.Empty;

    public string Name { get; private set; } = string.Empty;

    public string? Edition { get; private set; }

    public string MajorVersion { get; private set; } = string.Empty;

    public string? MinorVersion { get; private set; }

    /// <summary>The vendor's end-of-life date for this release, if known.</summary>
    public DateOnly? EolDate { get; private set; }

    /// <summary>Case-insensitive identity used to keep the catalogue free of duplicates.</summary>
    public string UniqueKey => Guard.Key(Vendor, Name, Edition, MajorVersion, MinorVersion);

    /// <summary>For example "Windows Server 2022 Datacenter 10.0".</summary>
    public string DisplayName =>
        string.Join(' ', new[] { Name, Edition, MinorVersion is null ? MajorVersion : $"{MajorVersion}.{MinorVersion}" }.Where(p => p is not null));

    public static OsCatalogEntry Create(OsReleaseDetails details)
    {
        var entry = new OsCatalogEntry(OsCatalogEntryId.New());
        entry.Revise(details);
        return entry;
    }

    /// <summary>The <see cref="UniqueKey"/> an entry with these details would have.</summary>
    public static string KeyFor(OsReleaseDetails details)
    {
        var valid = Validate(details);
        return Guard.Key(valid.Vendor, valid.Name, valid.Edition, valid.MajorVersion, valid.MinorVersion);
    }

    public void Revise(OsReleaseDetails details)
    {
        var valid = Validate(details);
        Family = valid.Family;
        Vendor = valid.Vendor;
        Name = valid.Name;
        Edition = valid.Edition;
        MajorVersion = valid.MajorVersion;
        MinorVersion = valid.MinorVersion;
        EolDate = valid.EolDate;
    }

    private static OsReleaseDetails Validate(OsReleaseDetails details)
    {
        ArgumentNullException.ThrowIfNull(details);
        return details with
        {
            Family = Guard.Defined(details.Family, "OS family"),
            Vendor = Guard.Required(details.Vendor, VendorMaxLength, "OS vendor"),
            Name = Guard.Required(details.Name, NameMaxLength, "OS name"),
            Edition = Guard.Optional(details.Edition, EditionMaxLength, "OS edition"),
            MajorVersion = Guard.Required(details.MajorVersion, VersionMaxLength, "Major version"),
            MinorVersion = Guard.Optional(details.MinorVersion, VersionMaxLength, "Minor version"),
        };
    }
}
