using Cmdb.Application.Applications;
using Cmdb.Domain.Inventory;

namespace Cmdb.Application.Tests.Applications;

public class ImpactCalculatorTests
{
    private readonly Dictionary<string, BusinessApplicationId> _ids = [];

    private BusinessApplicationId Id(string name) => _ids.TryGetValue(name, out var id) ? id : _ids[name] = BusinessApplicationId.New();

    /// <summary>Edges read "A needs B".</summary>
    private ApplicationGraph Graph(params (string From, string DependsOn)[] edges)
    {
        var dependencies = edges.Select(e => new DependencyEdge(Id(e.From), Id(e.DependsOn))).ToList();
        return new ApplicationGraph(_ids.ToDictionary(p => p.Value, p => p.Key), dependencies);
    }

    private static string[] Describe(IEnumerable<AffectedApplicationDto> affected) =>
        affected.Select(a => $"{a.Name} < {string.Join(" < ", a.Through.Select(t => t.Name))}").ToArray();

    [Fact]
    public void Follows_the_chain_and_gives_the_route_nearest_first()
    {
        var graph = Graph(("Portal", "Elastic"), ("Billing", "Portal"), ("Unrelated", "Other"));

        Assert.Equal(["Portal < Elastic", "Billing < Portal < Elastic"], Describe(ImpactCalculator.Affected(graph, [Id("Elastic")])));
    }

    [Fact]
    public void An_application_reached_two_ways_is_listed_once_by_its_shortest_route()
    {
        var graph = Graph(("B", "A"), ("C", "B"), ("D", "C"), ("D", "A"));

        Assert.Equal(["B < A", "D < A", "C < B < A"], Describe(ImpactCalculator.Affected(graph, [Id("A")])));
    }

    [Fact]
    public void Cycles_end_and_never_list_a_starting_application()
    {
        var graph = Graph(("A", "B"), ("B", "C"), ("C", "A"));

        Assert.Equal(["C < A", "B < C < A"], Describe(ImpactCalculator.Affected(graph, [Id("A")])));
        Assert.Equal(["C < A"], Describe(ImpactCalculator.Affected(graph, [Id("A"), Id("B")])));
    }

    [Fact]
    public void Nothing_depends_on_it() =>
        Assert.Empty(ImpactCalculator.Affected(Graph(("A", "B")), [Id("A")]));
}
