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

    [Theory]
    [InlineData("Cmdb.Domain.Inventory")]
    [InlineData("Cmdb.Domain.Catalog")]
    public void Inventory_and_catalog_do_not_depend_on_identity_or_audit(string contextNamespace)
    {
        const BindingFlags all = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;
        var types = DomainAssembly.GetTypes().Where(t => t.Namespace == contextNamespace).ToList();
        Assert.NotEmpty(types);

        var used = types.SelectMany(t =>
            t.GetFields(all).Select(f => f.FieldType)
                .Concat(t.GetProperties(all).Select(p => p.PropertyType))
                .Concat(t.GetMethods(all).SelectMany(m => m.GetParameters().Select(p => p.ParameterType).Append(m.ReturnType)))
                .Concat(t.GetConstructors(all).SelectMany(c => c.GetParameters().Select(p => p.ParameterType))));

        Assert.DoesNotContain(used, type => type.Namespace is "Cmdb.Domain.Identity" or "Cmdb.Domain.Audit");
    }
}
