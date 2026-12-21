using Cmdb.Domain.Common;

namespace Cmdb.Domain.Inventory;

/// <summary>Who an endpoint is for: customers (External) or other services in the zone (Internal).</summary>
public enum Exposure
{
    External = 1,
    Internal = 2,
}

/// <summary>The fields of an <see cref="Endpoint"/>, set together.</summary>
/// <param name="Url">The address.</param>
/// <param name="Exposure">External or Internal, which decides where the URL must be unique.</param>
/// <param name="Environment">The environment it serves. The VMs behind it are the component's placements in this environment.</param>
/// <param name="SiteName">The web server's own name for the site, such as an IIS site or Tomcat context.</param>
public sealed record EndpointDetails(EndpointUrl Url, Exposure Exposure, DeploymentEnvironment Environment, string? SiteName);

/// <summary>A URL that reaches a component in one environment. Part of the <see cref="BusinessApplication"/> aggregate.</summary>
public sealed class Endpoint : Entity<EndpointId>
{
    public const int SiteNameMaxLength = 200;

    internal Endpoint(EndpointId id, EndpointDetails details)
        : base(id) => Apply(details);

    // For the persistence layer.
    private Endpoint()
        : base(default)
    {
    }

    public EndpointUrl Url { get; private set; } = null!;

    public Exposure Exposure { get; private set; }

    public DeploymentEnvironment Environment { get; private set; }

    public string? SiteName { get; private set; }

    internal static EndpointDetails Validate(EndpointDetails details)
    {
        ArgumentNullException.ThrowIfNull(details);
        ArgumentNullException.ThrowIfNull(details.Url);
        return details with
        {
            Exposure = Guard.Defined(details.Exposure, "Exposure"),
            Environment = Guard.Defined(details.Environment, "Environment"),
            SiteName = Guard.Optional(details.SiteName, SiteNameMaxLength, "Site name"),
        };
    }

    internal void Apply(EndpointDetails details)
    {
        Url = details.Url;
        Exposure = details.Exposure;
        Environment = details.Environment;
        SiteName = details.SiteName;
    }
}
