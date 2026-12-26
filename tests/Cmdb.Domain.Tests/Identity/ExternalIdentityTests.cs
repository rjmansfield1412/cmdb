using Cmdb.Domain.Common;
using Cmdb.Domain.Identity;

namespace Cmdb.Domain.Tests.Identity;

public class ExternalIdentityTests
{
    private const string Issuer = "https://login.example.com/tenant";

    [Fact]
    public void Issuer_and_subject_are_both_compared_exactly_including_case()
    {
        var identity = ExternalIdentity.Create(Issuer, "abC");

        Assert.Equal(ExternalIdentity.Create(Issuer, "abC"), identity);
        Assert.NotEqual(ExternalIdentity.Create(Issuer, "abc"), identity);
        Assert.NotEqual(ExternalIdentity.Create(Issuer + "/", "abC"), identity);
    }

    [Fact]
    public void The_permanent_id_is_kept_as_it_is_or_refused_but_never_altered()
    {
        Assert.Equal(" abc ", ExternalIdentity.Create(Issuer, " abc ").Subject);
        var longest = new string('s', ExternalIdentity.SubjectMaxLength);
        Assert.Equal(longest, ExternalIdentity.Create(Issuer, longest).Subject);
        Assert.Throws<DomainException>(() => ExternalIdentity.Create(Issuer, longest + "s"));
        Assert.Throws<DomainException>(() => ExternalIdentity.Create(new string('i', ExternalIdentity.IssuerMaxLength + 1), "abc"));
    }

    [Theory]
    [InlineData(null, "abc")]
    [InlineData(" ", "abc")]
    [InlineData(Issuer, null)]
    [InlineData(Issuer, "")]
    [InlineData(Issuer, "a\nb")]
    public void Both_parts_are_required_and_free_of_control_characters(string? issuer, string? subject) =>
        Assert.Throws<DomainException>(() => ExternalIdentity.Create(issuer, subject));
}
