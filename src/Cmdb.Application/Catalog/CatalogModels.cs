using Cmdb.Domain.Catalog;

namespace Cmdb.Application.Catalog;

public sealed record OsEntryDto(
    Guid Id,
    OsFamily Family,
    string Vendor,
    string Name,
    string? Edition,
    string MajorVersion,
    string? MinorVersion,
    DateOnly? EolDate,
    string DisplayName)
{
    internal static OsEntryDto From(OsCatalogEntry entry) =>
        new(entry.Id.Value, entry.Family, entry.Vendor, entry.Name, entry.Edition, entry.MajorVersion, entry.MinorVersion, entry.EolDate, entry.DisplayName);
}

/// <summary>The fields a user supplies when creating or editing an OS catalogue entry.</summary>
public sealed record OsEntryInput(
    OsFamily Family,
    string? Vendor,
    string? Name,
    string? Edition,
    string? MajorVersion,
    string? MinorVersion,
    DateOnly? EolDate)
{
    internal OsReleaseDetails ToDetails() =>
        new(Family, Vendor ?? string.Empty, Name ?? string.Empty, Edition, MajorVersion ?? string.Empty, MinorVersion, EolDate);
}

public sealed record ProductDto(Guid Id, string? Vendor, string Name, ProductType Type)
{
    internal static ProductDto From(ProductCatalogEntry entry) => new(entry.Id.Value, entry.Vendor, entry.Name, entry.Type);
}

/// <summary>The fields a user supplies when creating or editing a product catalogue entry.</summary>
public sealed record ProductInput(string? Vendor, string? Name, ProductType Type)
{
    internal ProductDetails ToDetails() => new(Vendor, Name ?? string.Empty, Type);
}
