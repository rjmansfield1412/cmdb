using Cmdb.Domain.Catalog;
using Cmdb.Domain.Common;

namespace Cmdb.Domain.Tests.Catalog;

public class OsCatalogEntryTests
{
    [Fact]
    public void Create_sets_all_attributes()
    {
        var entry = OsCatalogEntry.Create(TestData.Windows2022());

        Assert.NotEqual(Guid.Empty, entry.Id.Value);
        Assert.Equal(OsFamily.Windows, entry.Family);
        Assert.Equal("Microsoft", entry.Vendor);
        Assert.Equal("Windows Server 2022", entry.Name);
        Assert.Equal("Datacenter", entry.Edition);
        Assert.Equal("10", entry.MajorVersion);
        Assert.Equal("0", entry.MinorVersion);
        Assert.Equal(new DateOnly(2031, 10, 14), entry.EolDate);
    }

    [Fact]
    public void Text_is_trimmed_and_blank_optional_values_become_null()
    {
        var entry = OsCatalogEntry.Create(new OsReleaseDetails(OsFamily.Unix, " Oracle ", " Solaris ", " ", " 11 ", "", null));

        Assert.Equal(("Oracle", "Solaris", "11"), (entry.Vendor, entry.Name, entry.MajorVersion));
        Assert.Null(entry.Edition);
        Assert.Null(entry.MinorVersion);
        Assert.Null(entry.EolDate);
    }

    [Fact]
    public void Required_values_and_family_are_validated()
    {
        var valid = TestData.Rhel9();

        Assert.Throws<DomainException>(() => OsCatalogEntry.Create(valid with { Vendor = " " }));
        Assert.Throws<DomainException>(() => OsCatalogEntry.Create(valid with { Name = "" }));
        Assert.Throws<DomainException>(() => OsCatalogEntry.Create(valid with { MajorVersion = " " }));
        Assert.Throws<DomainException>(() => OsCatalogEntry.Create(valid with { MajorVersion = new string('9', 33) }));
        Assert.Throws<DomainException>(() => OsCatalogEntry.Create(valid with { Family = (OsFamily)0 }));
        Assert.Throws<DomainException>(() => OsCatalogEntry.Create(valid with { Family = (OsFamily)99 }));
    }

    [Fact]
    public void Revise_replaces_the_attributes()
    {
        var entry = OsCatalogEntry.Create(TestData.Windows2022());

        entry.Revise(TestData.Windows2022("Standard") with { EolDate = null });

        Assert.Equal("Standard", entry.Edition);
        Assert.Null(entry.EolDate);
    }

    [Fact]
    public void Unique_key_ignores_case_and_covers_vendor_name_edition_and_versions()
    {
        var a = OsCatalogEntry.Create(TestData.Windows2022());
        var b = OsCatalogEntry.Create(TestData.Windows2022() with { Vendor = "MICROSOFT", Name = "windows server 2022", Edition = "DATACENTER" });
        var c = OsCatalogEntry.Create(TestData.Windows2022("Standard"));
        var d = OsCatalogEntry.Create(TestData.Windows2022() with { MinorVersion = null });

        Assert.Equal(a.UniqueKey, b.UniqueKey);
        Assert.NotEqual(a.UniqueKey, c.UniqueKey);
        Assert.NotEqual(a.UniqueKey, d.UniqueKey);
        Assert.Equal(a.UniqueKey, OsCatalogEntry.KeyFor(TestData.Windows2022()));
    }

    [Fact]
    public void Display_name_reads_naturally()
    {
        Assert.Equal("Windows Server 2022 Datacenter 10.0", OsCatalogEntry.Create(TestData.Windows2022()).DisplayName);
        Assert.Equal("Solaris 11", OsCatalogEntry.Create(new OsReleaseDetails(OsFamily.Unix, "Oracle", "Solaris", null, "11", null, null)).DisplayName);
    }
}
