using Cmdb.Domain.Common;
using Cmdb.Domain.Inventory;

namespace Cmdb.Domain.Tests.Inventory;

public class MachineNameTests
{
    [Theory]
    [InlineData("web-01")]
    [InlineData("SQL01.corp.local")]
    [InlineData("a")]
    [InlineData("app_server_7")]
    public void Accepts_valid_names(string value) => Assert.Equal(value, MachineName.Create(value).Value);

    [Fact]
    public void Trims_surrounding_whitespace() => Assert.Equal("web-01", MachineName.Create("  web-01 ").Value);

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("-web")]
    [InlineData(".web")]
    [InlineData("web 01")]
    [InlineData("web/01")]
    [InlineData("wéb01")]
    public void Rejects_invalid_names(string value) => Assert.Throws<DomainException>(() => MachineName.Create(value));

    [Fact]
    public void Rejects_names_longer_than_63_characters()
    {
        Assert.Equal(63, MachineName.Create(new string('a', 63)).Value.Length);
        Assert.Throws<DomainException>(() => MachineName.Create(new string('a', 64)));
    }

    [Fact]
    public void Compares_case_insensitively()
    {
        Assert.Equal(MachineName.Create("WEB-01"), MachineName.Create("web-01"));
        Assert.Equal(MachineName.Create("WEB-01").GetHashCode(), MachineName.Create("web-01").GetHashCode());
        Assert.Equal("WEB-01", MachineName.Create("web-01").Normalized);
    }
}
