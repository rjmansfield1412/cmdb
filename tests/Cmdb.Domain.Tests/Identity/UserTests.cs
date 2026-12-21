using Cmdb.Domain.Common;
using Cmdb.Domain.Identity;

namespace Cmdb.Domain.Tests.Identity;

public class UserTests
{
    [Fact]
    public void Username_is_trimmed_and_compared_ignoring_case_including_accents()
    {
        var name = Username.Create("  José.Müller ");

        Assert.Equal("José.Müller", name.Value);
        Assert.Equal(Username.Create("JOSÉ.MÜLLER"), name);
        Assert.Equal("JOSÉ.MÜLLER", name.Normalized);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("   ")]
    [InlineData("tab\tname")]
    public void Username_rejects_blank_and_control_characters(string? value) =>
        Assert.Throws<DomainException>(() => Username.Create(value));

    [Fact]
    public void Username_rejects_more_than_100_characters()
    {
        Username.Create(new string('a', 100));
        Assert.Throws<DomainException>(() => Username.Create(new string('a', 101)));
    }

    [Fact]
    public void New_user_has_its_username_as_display_name()
    {
        var user = User.Create(Username.Create("rob"));

        Assert.NotEqual(default, user.Id);
        Assert.Equal(("rob", "rob"), (user.Username.Value, user.DisplayName));
    }
}
