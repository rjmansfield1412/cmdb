using System.Globalization;
using Cmdb.Application.Identity;
using Cmdb.Domain.Identity;

namespace Cmdb.Api.Identity;

/// <summary>How to reach the identity provider, and which of its groups give a role. A class, not a record, so printing it can't show the secret.</summary>
internal sealed class SingleSignOnOptions
{
    public required Uri Authority { get; init; }

    public required string ClientId { get; init; }

    public required string ClientSecret { get; init; }

    public required string RoleClaim { get; init; }

    public required RoleGroups Groups { get; init; }
}

/// <summary>
/// The <c>SignIn</c> settings, read and checked once at startup. Anything missing or invalid stops the CMDB starting,
/// with a message naming the setting: a wrong guess here could give everyone full rights.
/// </summary>
internal sealed class SignInOptions
{
    private const string Section = "SignIn";
    private const string SingleSignOnSection = $"{Section}:SingleSignOn";

    private static readonly TimeSpan DefaultDuration = TimeSpan.FromHours(4);
    private static readonly TimeSpan MinDuration = TimeSpan.FromMinutes(15);
    private static readonly TimeSpan MaxDuration = TimeSpan.FromHours(24);

    public required SignInMode Mode { get; init; }

    /// <summary>How long a sign-in lasts, counted from signing in.</summary>
    public required TimeSpan Duration { get; init; }

    /// <summary>Set only in single sign-on mode. The other modes ignore these settings, so they can stay in place while single sign-on is down.</summary>
    public required SingleSignOnOptions? SingleSignOn { get; init; }

    public static SignInOptions Read(IConfiguration configuration, bool isDevelopment)
    {
        var mode = ReadMode(configuration);
        return new SignInOptions
        {
            Mode = mode,
            Duration = ReadDuration(configuration),
            SingleSignOn = mode == SignInMode.SingleSignOn ? ReadSingleSignOn(configuration, isDevelopment) : null,
        };
    }

    private static SignInMode ReadMode(IConfiguration configuration)
    {
        const string key = $"{Section}:Mode";
        var names = Enum.GetNames<SignInMode>();
        var value = configuration[key]?.Trim();
        return Array.Find(names, n => string.Equals(n, value, StringComparison.OrdinalIgnoreCase)) is { } name
            ? Enum.Parse<SignInMode>(name)
            : throw Invalid(key, $"{(string.IsNullOrEmpty(value) ? "is missing" : $"'{value}' is not a sign-in mode")}. Use one of: {string.Join(", ", names)}.");
    }

    private static TimeSpan ReadDuration(IConfiguration configuration)
    {
        const string key = $"{Section}:Duration";
        var value = configuration[key]?.Trim();
        if (string.IsNullOrEmpty(value))
        {
            return DefaultDuration;
        }

        // .NET reads "24:00:00" as 24 days, but nobody writing it means that.
        var duration = value == "24:00:00" ? MaxDuration
            : TimeSpan.TryParse(value, CultureInfo.InvariantCulture, out var parsed) ? parsed
            : TimeSpan.Zero;
        return duration >= MinDuration && duration <= MaxDuration
            ? duration
            : throw Invalid(key, $"'{value}' is not valid. Use hours:minutes:seconds, from 00:15:00 to 24:00:00.");
    }

    private static SingleSignOnOptions ReadSingleSignOn(IConfiguration configuration, bool isDevelopment) => new()
    {
        Authority = ReadAuthority(configuration, isDevelopment),
        ClientId = Required(configuration, $"{SingleSignOnSection}:ClientId"),
        ClientSecret = Required(configuration, $"{SingleSignOnSection}:ClientSecret"),
        RoleClaim = configuration[$"{SingleSignOnSection}:RoleClaim"] is null ? "groups" : Required(configuration, $"{SingleSignOnSection}:RoleClaim"),
        Groups = new RoleGroups(ReadGroups(configuration, "Editors"), ReadGroups(configuration, "Administrators")),
    };

    private static Uri ReadAuthority(IConfiguration configuration, bool isDevelopment)
    {
        const string key = $"{SingleSignOnSection}:Authority";
        var value = Required(configuration, key);
        return Uri.TryCreate(value, UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttps || (isDevelopment && uri.Scheme == Uri.UriSchemeHttp))
            ? uri
            : throw Invalid(key, $"'{value}' is not valid. Use the provider's full address, starting with https://.");
    }

    private static List<string> ReadGroups(IConfiguration configuration, string role)
    {
        var key = $"{SingleSignOnSection}:{role}";
        var section = configuration.GetSection(key);
        var groups = section.GetChildren().Select(c => c.Value?.Trim() ?? string.Empty).ToList();

        // One name instead of a list would otherwise be ignored without a word.
        return section.Value is { Length: > 0 } || groups.Count == 0 || groups.Exists(string.IsNullOrWhiteSpace)
            ? throw Invalid(key, "must be a list of at least one of the provider's groups, with no blank names.")
            : groups;
    }

    private static string Required(IConfiguration configuration, string key) =>
        configuration[key]?.Trim() is { Length: > 0 } value ? value : throw Invalid(key, "is missing.");

    private static InvalidOperationException Invalid(string key, string problem) => new($"The setting {key} {problem}");
}
