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

    [Fact]
    public void Controllers_depend_only_on_application_use_cases()
    {
        var controllers = typeof(Program).Assembly.GetTypes().Where(t => t.Name.EndsWith("Controller", StringComparison.Ordinal) && !t.IsAbstract).ToList();
        Assert.NotEmpty(controllers);

        var dependencies = controllers.SelectMany(c => c.GetConstructors().SelectMany(ctor => ctor.GetParameters())).Select(p => p.ParameterType);
        Assert.All(dependencies, type => Assert.StartsWith("Cmdb.Application.", type.FullName, StringComparison.Ordinal));
    }
}
