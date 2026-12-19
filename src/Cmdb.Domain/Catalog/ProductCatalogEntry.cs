using Cmdb.Domain.Common;

namespace Cmdb.Domain.Catalog;

/// <summary>
/// A software product other than an operating system (for example IIS or Apache Tomcat), maintained by administrators.
/// Aggregate root of the Catalog context. Unique by vendor and name, ignoring case.
/// </summary>
public sealed class ProductCatalogEntry : AggregateRoot<ProductCatalogEntryId>
{
    public const int VendorMaxLength = 100;
    public const int NameMaxLength = 200;

    private ProductCatalogEntry(ProductCatalogEntryId id)
        : base(id)
    {
    }

    public string? Vendor { get; private set; }

    public string Name { get; private set; } = string.Empty;

    public ProductType Type { get; private set; }

    /// <summary>Case-insensitive identity used to keep the catalogue free of duplicates.</summary>
    public string UniqueKey => Guard.Key(Vendor, Name);

    public static ProductCatalogEntry Create(ProductDetails details)
    {
        var entry = new ProductCatalogEntry(ProductCatalogEntryId.New());
        entry.Revise(details);
        return entry;
    }

    /// <summary>The <see cref="UniqueKey"/> an entry with these details would have.</summary>
    public static string KeyFor(ProductDetails details)
    {
        var valid = Validate(details);
        return Guard.Key(valid.Vendor, valid.Name);
    }

    public void Revise(ProductDetails details)
    {
        var valid = Validate(details);
        Vendor = valid.Vendor;
        Name = valid.Name;
        Type = valid.Type;
    }

    private static ProductDetails Validate(ProductDetails details)
    {
        ArgumentNullException.ThrowIfNull(details);
        return details with
        {
            Vendor = Guard.Optional(details.Vendor, VendorMaxLength, "Vendor"),
            Name = Guard.Required(details.Name, NameMaxLength, "Product name"),
            Type = Guard.Defined(details.Type, "Product type"),
        };
    }
}
