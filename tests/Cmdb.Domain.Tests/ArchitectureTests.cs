using System.Reflection;

namespace Cmdb.Domain.Tests;

/// <summary>
/// Guards the DDD layering rules: the domain depends on nothing else in the solution,
/// and has no knowledge of persistence or web frameworks.
/// </summary>
public class ArchitectureTests
{
    private static readonly Assembly DomainAssembly = typeof(AssemblyMarker).Assembly;

    [Theory]
    [InlineData("Cmdb.Application")]
    [InlineData("Cmdb.Infrastructure")]
    [InlineData("Cmdb.Api")]
    public void Domain_does_not_reference_outer_layers(string forbidden)
    {
        var references = DomainAssembly.GetReferencedAssemblies().Select(a => a.Name);
        Assert.DoesNotContain(forbidden, references);
    }

    [Theory]
    [InlineData("Microsoft.EntityFrameworkCore")]
    [InlineData("Microsoft.AspNetCore")]
    public void Domain_does_not_reference_frameworks(string forbiddenPrefix)
    {
        var references = DomainAssembly.GetReferencedAssemblies().Select(a => a.Name ?? string.Empty);
        Assert.DoesNotContain(references, name => name.StartsWith(forbiddenPrefix, StringComparison.Ordinal));
    }
}
