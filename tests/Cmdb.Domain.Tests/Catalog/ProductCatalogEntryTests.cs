using Cmdb.Domain.Catalog;
using Cmdb.Domain.Common;

namespace Cmdb.Domain.Tests.Catalog;

public class ProductCatalogEntryTests
{
    [Fact]
    public void Create_sets_attributes()
    {
        var product = ProductCatalogEntry.Create(TestData.Iis());

        Assert.NotEqual(Guid.Empty, product.Id.Value);
        Assert.Equal(("Microsoft", "IIS", ProductType.Middleware), (product.Vendor, product.Name, product.Type));
    }

    [Fact]
    public void Vendor_is_optional_and_name_and_type_are_required()
    {
        Assert.Null(ProductCatalogEntry.Create(new ProductDetails(" ", "In-house billing", ProductType.Application)).Vendor);
        Assert.Throws<DomainException>(() => ProductCatalogEntry.Create(TestData.Iis() with { Name = " " }));
        Assert.Throws<DomainException>(() => ProductCatalogEntry.Create(TestData.Iis() with { Name = new string('n', 201) }));
        Assert.Throws<DomainException>(() => ProductCatalogEntry.Create(TestData.Iis() with { Type = (ProductType)0 }));
        Assert.Throws<DomainException>(() => ProductCatalogEntry.Create(TestData.Iis() with { Vendor = "A\u001fB" }));
    }

    [Fact]
    public void Revise_replaces_the_attributes()
    {
        var product = ProductCatalogEntry.Create(TestData.Iis());

        product.Revise(new ProductDetails("Microsoft", "Internet Information Services", ProductType.Middleware));

        Assert.Equal("Internet Information Services", product.Name);
    }

    [Fact]
    public void Unique_key_is_the_name_alone_ignoring_case()
    {
        var a = ProductCatalogEntry.Create(TestData.Iis());

        Assert.Equal(a.UniqueKey, ProductCatalogEntry.KeyFor(new ProductDetails("microsoft", "iis", ProductType.Other)));
        Assert.Equal(a.UniqueKey, ProductCatalogEntry.KeyFor(new ProductDetails(null, "IIS", ProductType.Middleware)));
        Assert.Equal(a.UniqueKey, ProductCatalogEntry.KeyFor(new ProductDetails("Someone else", "Iis", ProductType.Middleware)));
        Assert.NotEqual(a.UniqueKey, ProductCatalogEntry.KeyFor(new ProductDetails("Microsoft", "IIS Express", ProductType.Middleware)));
    }

    [Fact]
    public void Container_platform_is_a_product_type()
    {
        var rancher = ProductCatalogEntry.Create(new ProductDetails("SUSE", "Rancher", ProductType.ContainerPlatform));

        Assert.Equal(ProductType.ContainerPlatform, rancher.Type);
    }
}
