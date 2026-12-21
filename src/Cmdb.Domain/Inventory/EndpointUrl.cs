using System.Text.RegularExpressions;
using Cmdb.Domain.Common;

namespace Cmdb.Domain.Inventory;

/// <summary>
/// The http or https URL of an <see cref="Endpoint"/>, kept in one canonical form so that equal URLs are equal
/// text: lower-case scheme and host, no default port, no trailing slash, and
/// upper-case percent-escapes. The rest of the path keeps its case.
/// User names, passwords, query strings and fragments are refused, so credentials can't be stored by accident.
/// </summary>
public sealed partial record EndpointUrl
{
    public const int MaxLength = 500;

    private EndpointUrl(string value, string host)
    {
        Value = value;
        Host = host;
    }

    public string Value { get; }

    /// <summary>The host name alone, in lower case.</summary>
    public string Host { get; }

    public static EndpointUrl Create(string? value)
    {
        var text = Guard.Required(value, MaxLength, "URL");
        if (!Uri.TryCreate(text, UriKind.Absolute, out var uri)
            || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)
            || string.IsNullOrEmpty(uri.Host))
        {
            throw new DomainException("URL must be a full http or https address, such as https://portal.example.com/orders.");
        }

        if (uri.UserInfo.Length > 0)
        {
            throw new DomainException("URL must not contain a user name or password.");
        }

        if (text.Contains('?', StringComparison.Ordinal) || text.Contains('#', StringComparison.Ordinal))
        {
            throw new DomainException("URL must not contain a query string or fragment.");
        }

        var host = CanonicalHost(uri);
        var port = uri.IsDefaultPort ? string.Empty : $":{uri.Port}";

        var path = PercentEscape().Replace(uri.AbsolutePath, escape => escape.Value.ToUpperInvariant()).TrimEnd('/');

        // Escaping can make the text longer, so the canonical form is checked too.
        var canonical = Guard.Required($"{uri.Scheme}://{host}{port}{path}", MaxLength, "URL");
        return new EndpointUrl(canonical, host);
    }

    public override string ToString() => Value;

    /// <summary>Lower case, international names in their ASCII form, and no trailing dot.</summary>
    internal static string CanonicalHost(Uri uri)
    {
        try
        {
            return uri.HostNameType == UriHostNameType.IPv6 ? uri.Host : uri.IdnHost.TrimEnd('.').ToLowerInvariant();
        }
        catch (UriFormatException ex)
        {
            // Some hosts parse as part of a URL but have no valid ASCII form, such as one with an invisible character.
            throw new DomainException($"'{uri.Host}' is not a valid host name.", ex);
        }
    }

    [GeneratedRegex("%[0-9a-fA-F]{2}")]
    private static partial Regex PercentEscape();
}
