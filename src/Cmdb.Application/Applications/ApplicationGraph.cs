using Cmdb.Domain.Inventory;

namespace Cmdb.Application.Applications;

/// <summary>One application needing another.</summary>
public sealed record DependencyEdge(BusinessApplicationId From, BusinessApplicationId DependsOn);

/// <summary>Every application in a zone by id, and the dependencies between them. Dependencies never leave a zone.</summary>
public sealed record ApplicationGraph(IReadOnlyDictionary<BusinessApplicationId, string> Names, IReadOnlyList<DependencyEdge> Dependencies)
{
    internal ApplicationReferenceDto Reference(BusinessApplicationId id) => new(id.Value, Names.GetValueOrDefault(id, id.ToString()));
}

/// <summary>Reads a zone's application names and dependencies without loading the applications. Implemented in Infrastructure.</summary>
public interface IApplicationGraphQuery
{
    Task<ApplicationGraph> GetZoneGraphAsync(AvailabilityZoneId zoneId, CancellationToken cancellationToken = default);
}

/// <summary>Works out which applications depend, directly or through others, on the ones that fail.</summary>
public static class ImpactCalculator
{
    /// <summary>
    /// Breadth-first from the causes, so each application is found once, by a shortest route, and cycles end.
    /// The causes themselves are not listed. Nearest first, then by name.
    /// </summary>
    public static IReadOnlyList<AffectedApplicationDto> Affected(ApplicationGraph graph, IReadOnlyCollection<BusinessApplicationId> causes)
    {
        ArgumentNullException.ThrowIfNull(graph);
        ArgumentNullException.ThrowIfNull(causes);
        var dependants = graph.Dependencies.ToLookup(e => e.DependsOn, e => e.From);
        string Name(BusinessApplicationId id) => graph.Reference(id).Name;

        // Each application found, and the one it was reached from. Causes were reached from nowhere.
        var reachedFrom = causes.Distinct().ToDictionary(id => id, _ => (BusinessApplicationId?)null);
        var level = reachedFrom.Keys.OrderBy(Name, StringComparer.OrdinalIgnoreCase).ToList();
        var affected = new List<AffectedApplicationDto>();
        while (level.Count > 0)
        {
            var next = new List<BusinessApplicationId>();
            foreach (var current in level)
            {
                foreach (var dependant in dependants[current])
                {
                    if (reachedFrom.TryAdd(dependant, current))
                    {
                        next.Add(dependant);
                    }
                }
            }

            level = next.OrderBy(Name, StringComparer.OrdinalIgnoreCase).ToList();
            affected.AddRange(level.Select(id => new AffectedApplicationDto(id.Value, Name(id), Route(id))));
        }

        return affected;

        List<ApplicationReferenceDto> Route(BusinessApplicationId id)
        {
            var route = new List<ApplicationReferenceDto>();
            for (var step = reachedFrom[id]; step is { } through; step = reachedFrom[through])
            {
                route.Add(graph.Reference(through));
            }

            return route;
        }
    }
}
