using Cmdb.Domain.Common;
using Cmdb.Domain.Inventory;

namespace Cmdb.Domain.Tests.Inventory;

public class AvailabilityZoneTests
{
    [Fact]
    public void Create_sets_name_and_description()
    {
        var zone = AvailabilityZone.Create(AvailabilityZoneName.Create("UK South 1"), "  London DC  ");

        Assert.NotEqual(Guid.Empty, zone.Id.Value);
        Assert.Equal("UK South 1", zone.Name.Value);
        Assert.Equal("London DC", zone.Description);
    }

    [Fact]
    public void Blank_description_is_stored_as_null()
    {
        var zone = AvailabilityZone.Create(AvailabilityZoneName.Create("eu-west-1a"), "   ");
        Assert.Null(zone.Description);
    }

    [Fact]
    public void Rename_and_describe_change_state()
    {
        var zone = AvailabilityZone.Create(AvailabilityZoneName.Create("old"), null);

        zone.Rename(AvailabilityZoneName.Create("new"));
        zone.Describe("Primary region");

        Assert.Equal("new", zone.Name.Value);
        Assert.Equal("Primary region", zone.Description);
    }

    [Fact]
    public void Description_longer_than_500_characters_is_rejected() =>
        Assert.Throws<DomainException>(() => AvailabilityZone.Create(AvailabilityZoneName.Create("z"), new string('x', 501)));

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    public void Zone_name_must_not_be_blank(string value) =>
        Assert.Throws<DomainException>(() => AvailabilityZoneName.Create(value));

    [Fact]
    public void Zone_name_allows_spaces_but_not_more_than_64_characters()
    {
        Assert.Equal("UK South", AvailabilityZoneName.Create(" UK South ").Value);
        Assert.Throws<DomainException>(() => AvailabilityZoneName.Create(new string('a', 65)));
    }

    [Fact]
    public void Zone_names_compare_case_insensitively() =>
        Assert.Equal(AvailabilityZoneName.Create("UK South"), AvailabilityZoneName.Create("uk south"));
}
