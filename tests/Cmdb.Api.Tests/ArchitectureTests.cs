using System.Reflection;

namespace Cmdb.Api.Tests;

/// <summary>Only Infrastructure may know which database technology is in use.</summary>
public class ArchitectureTests
{
    public static TheoryData<string> LayersWithoutEfCore => new() { "Cmdb.Domain", "Cmdb.Application", "Cmdb.Api" };

    [Theory]
    [MemberData(nameof(LayersWithoutEfCore))]
    public void Only_infrastructure_references_ef_core(string assemblyName)
    {
        var references = Assembly.Load(assemblyName).GetReferencedAssemblies().Select(a => a.Name ?? string.Empty);
        Assert.DoesNotContain(references, name => name.StartsWith("Microsoft.EntityFrameworkCore", StringComparison.Ordinal));
    }
}
