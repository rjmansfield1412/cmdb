namespace Cmdb.Domain.Catalog;

/// <summary>Identity of an <see cref="OsCatalogEntry"/>.</summary>
public readonly record struct OsCatalogEntryId(Guid Value)
{
    public static OsCatalogEntryId New() => new(Guid.CreateVersion7());

    public override string ToString() => Value.ToString();
}

/// <summary>Identity of a <see cref="ProductCatalogEntry"/>.</summary>
public readonly record struct ProductCatalogEntryId(Guid Value)
{
    public static ProductCatalogEntryId New() => new(Guid.CreateVersion7());

    public override string ToString() => Value.ToString();
}

/// <summary>Identity of a <see cref="Team"/>.</summary>
public readonly record struct TeamId(Guid Value)
{
    public static TeamId New() => new(Guid.CreateVersion7());

    public override string ToString() => Value.ToString();
}
