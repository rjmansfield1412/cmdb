namespace Cmdb.Api.Identity;

/// <summary>
/// Where to go after signing in. The same rules as <c>web/src/lib/returnTo.ts</c>: only addresses inside the CMDB, so
/// a link can't use the sign-in to send someone elsewhere.
/// </summary>
internal static class ReturnAddress
{
    public const string Home = "/";

    /// <summary>The address travels inside the one the provider gets, and long addresses are cut or refused on the way.</summary>
    private const int MaxLength = 1500;

    private static readonly Uri Site = new("https://cmdb.invalid");

    /// <summary>The address, escaped for a redirect, or <see cref="Home"/> when it isn't safe.</summary>
    public static string Safe(string? value)
    {
        // Browsers drop tabs and newlines and read backslashes as slashes, so "/\t/evil.example" would leave the site.
        if (string.IsNullOrEmpty(value)
            || value[0] != '/'
            || value.StartsWith("//", StringComparison.Ordinal)
            || value.StartsWith("/sign-in", StringComparison.Ordinal)
            || value.Any(c => char.IsControl(c) || c == '\\')
            || !Uri.TryCreate(Site, value, out var address)
            || address.GetLeftPart(UriPartial.Authority) != Site.GetLeftPart(UriPartial.Authority))
        {
            return Home;
        }

        // Resolving "/.//evil.example" leaves "//evil.example", so check the result too.
        var path = address.GetComponents(UriComponents.PathAndQuery | UriComponents.Fragment, UriFormat.UriEscaped);
        return path.StartsWith("//", StringComparison.Ordinal) || path.Length > MaxLength ? Home : path;
    }
}
