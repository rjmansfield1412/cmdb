using Cmdb.Domain.Common;

namespace Cmdb.Domain.Identity;

/// <summary>
/// The identity provider's permanent ID for a person: who issued it and the ID itself. Compared exactly, including
/// case. Usernames and email addresses can change or be reused, so people are only ever recognised by this.
/// </summary>
public sealed record ExternalIdentity
{
    public const int IssuerMaxLength = 500;

    /// <summary>OpenID Connect allows at most 255 characters.</summary>
    public const int SubjectMaxLength = 255;

    private ExternalIdentity(string issuer, string subject)
    {
        Issuer = issuer;
        Subject = subject;
    }

    /// <summary>The provider's own address, as it writes it.</summary>
    public string Issuer { get; }

    /// <summary>The provider's ID for the person. Means nothing without the issuer.</summary>
    public string Subject { get; }

    public static ExternalIdentity Create(string? issuer, string? subject) =>
        new(Exact(issuer, IssuerMaxLength, "Identity issuer"), Exact(subject, SubjectMaxLength, "Identity subject"));

    /// <summary>Refuses a bad value rather than trimming or shortening it: an altered ID could be someone else's.</summary>
    private static string Exact(string? value, int maxLength, string what) =>
        string.IsNullOrWhiteSpace(value) ? throw new DomainException($"{what} is required.")
        : value.Length > maxLength ? throw new DomainException($"{what} must be at most {maxLength} characters.")
        : value.Any(char.IsControl) ? throw new DomainException($"{what} must not contain control characters.")
        : value;
}
