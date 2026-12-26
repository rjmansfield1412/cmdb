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

    [Fact]
    public void A_username_only_user_has_no_external_identity()
    {
        var user = User.Create(Username.Create("rob"));

        Assert.Null(user.ExternalIdentity);
        Assert.False(user.IsVerified);
    }

    [Fact]
    public void A_single_sign_on_user_keeps_its_identity_when_the_provider_changes_the_names()
    {
        var identity = ExternalIdentity.Create("https://login.example.com", "abc");
        var user = User.CreateFromProvider(identity, "rob@example.com", "Rob Mansfield");
        var id = user.Id;

        user.UpdateFromProvider("robert@example.com", "Robert Mansfield");

        Assert.Equal((id, identity, true), (user.Id, user.ExternalIdentity, user.IsVerified));
        Assert.Equal(("robert@example.com", "Robert Mansfield"), (user.Username.Value, user.DisplayName));
    }

    [Fact]
    public void Names_from_the_provider_are_shortened_never_refused()
    {
        var identity = ExternalIdentity.Create("https://login.example.com", "abc");

        var user = User.CreateFromProvider(identity, new string('u', 300), new string('d', 300));

        Assert.Equal(new string('u', Username.MaxLength), user.Username.Value);
        Assert.Equal(new string('d', User.DisplayNameMaxLength), user.DisplayName);
    }

    [Fact]
    public void Shortening_never_leaves_half_a_character_or_a_trailing_space()
    {
        var identity = ExternalIdentity.Create("https://login.example.com", "abc");

        var emoji = User.CreateFromProvider(identity, new string('u', Username.MaxLength - 1) + "😀", null);
        var space = User.CreateFromProvider(identity, new string('u', Username.MaxLength - 1) + " x", null);

        Assert.Equal(new string('u', Username.MaxLength - 1), emoji.Username.Value);
        Assert.Equal(new string('u', Username.MaxLength - 1), space.Username.Value);
    }

    [Theory]
    [InlineData("rob\t\nm", "Rob\u0007 M", "robm", "Rob M")]
    [InlineData("rob", " ", "rob", "rob")]
    [InlineData(null, "Rob M", "Rob M", "Rob M")]
    [InlineData(" ", null, "abc", "abc")]
    public void Missing_or_unusable_names_fall_back_to_the_next_best(string? username, string? displayName, string expectedUsername, string expectedDisplayName)
    {
        var user = User.CreateFromProvider(ExternalIdentity.Create("https://login.example.com", "abc"), username, displayName);

        Assert.Equal((expectedUsername, expectedDisplayName), (user.Username.Value, user.DisplayName));
    }

    [Fact]
    public void The_provider_cannot_rename_a_username_only_user() =>
        Assert.Throws<InvalidOperationException>(() => User.Create(Username.Create("rob")).UpdateFromProvider("ann", "Ann"));
}
