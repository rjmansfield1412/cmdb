using Cmdb.Domain.Common;

namespace Cmdb.Domain.Inventory;

/// <summary>The domain that an availability zone's External URLs live under, such as eu.example.com. Kept in lower case.</summary>
public sealed record ExternalDomain
{
    public const int MaxLength = 253;

    private ExternalDomain(string value) => Value = value;

    public string Value { get; }

    public static ExternalDomain Create(string? value)
    {
        var text = Guard.Required(value, MaxLength, "External domain").TrimEnd('.');
        if (Uri.CheckHostName(text) != UriHostNameType.Dns || !text.Contains('.', StringComparison.Ordinal)
            || !Uri.TryCreate($"https://{text}", UriKind.Absolute, out var uri))
        {
            throw new DomainException("External domain must be a domain name on its own, such as eu.example.com.");
        }

        return new ExternalDomain(Guard.Required(EndpointUrl.CanonicalHost(uri), MaxLength, "External domain"));
    }

    /// <summary>True when the URL's host is this domain or a name below it.</summary>
    public bool Covers(EndpointUrl url)
    {
        ArgumentNullException.ThrowIfNull(url);
        return url.Host == Value || url.Host.EndsWith($".{Value}", StringComparison.Ordinal);
    }

    public override string ToString() => Value;
}
