using Cmdb.Domain.Common;
using Cmdb.Domain.Inventory;

namespace Cmdb.Domain.Tests.Inventory;

public class ComponentVersionTests
{
    [Theory]
    [InlineData("10.0.17763", "10.0.17763")]
    [InlineData(" 2019 CU12 ", "2019 CU12")]
    [InlineData("8.5", "8.5")]
    public void Accepts_free_form_versions(string input, string expected) =>
        Assert.Equal(expected, ComponentVersion.Create(input).Value);

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    public void Rejects_blank_versions(string value) => Assert.Throws<DomainException>(() => ComponentVersion.Create(value));

    [Fact]
    public void Rejects_versions_longer_than_64_characters() =>
        Assert.Throws<DomainException>(() => ComponentVersion.Create(new string('1', 65)));

    [Fact]
    public void Compares_case_insensitively() =>
        Assert.Equal(ComponentVersion.Create("2019 cu12"), ComponentVersion.Create("2019 CU12"));
}
