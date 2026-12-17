using System.Reflection;

namespace Cmdb.Application.Tests;

/// <summary>The application layer may use the domain, but never infrastructure or the web host.</summary>
public class ArchitectureTests
{
    private static readonly Assembly ApplicationAssembly = typeof(AssemblyMarker).Assembly;

    [Theory]
    [InlineData("Cmdb.Infrastructure")]
    [InlineData("Cmdb.Api")]
    public void Application_does_not_reference_outer_layers(string forbidden)
    {
        var references = ApplicationAssembly.GetReferencedAssemblies().Select(a => a.Name);
        Assert.DoesNotContain(forbidden, references);
    }
}
