using Cmdb.Domain.Common;

namespace Cmdb.Domain.Identity;

/// <summary>
/// Which of the identity provider's groups give which role. Names are compared exactly, so a group that only looks
/// like a configured one gives nothing.
/// </summary>
public sealed class RoleGroups
{
    private readonly HashSet<string> _editors;
    private readonly HashSet<string> _administrators;

    public RoleGroups(IEnumerable<string> editors, IEnumerable<string> administrators)
    {
        _editors = ToSet(editors);
        _administrators = ToSet(administrators);
    }

    /// <summary>No groups at all: everyone is a Reader.</summary>
    public static RoleGroups None { get; } = new([], []);

    /// <summary>The highest role any of the groups gives, or Reader when none of them gives one.</summary>
    public Role RoleFor(IReadOnlyCollection<string> groups)
    {
        ArgumentNullException.ThrowIfNull(groups);
        return groups.Any(_administrators.Contains) ? Role.Administrator
            : groups.Any(_editors.Contains) ? Role.Editor
            : Role.Reader;
    }

    private static HashSet<string> ToSet(IEnumerable<string> groups)
    {
        var set = groups.ToHashSet(StringComparer.Ordinal);
        return set.Any(string.IsNullOrWhiteSpace) ? throw new DomainException("A group that gives a role must have a name.") : set;
    }
}
