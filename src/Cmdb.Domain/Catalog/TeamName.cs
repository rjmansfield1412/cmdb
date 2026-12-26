using Cmdb.Domain.Common;

namespace Cmdb.Domain.Catalog;

/// <summary>The unique name of a team. Compared case-insensitively (accented letters included).</summary>
public sealed record TeamName
{
    public const int MaxLength = 200;

    private TeamName(string value) => Value = value;

    public string Value { get; }

    /// <summary>Upper-case form used for case-insensitive equality and the unique index.</summary>
    public string Normalized => Value.ToUpperInvariant();

    public static TeamName Create(string? value) => new(Guard.Required(value, MaxLength, "Team name"));

    public bool Equals(TeamName? other) =>
        other is not null && string.Equals(Normalized, other.Normalized, StringComparison.Ordinal);

    public override int GetHashCode() => StringComparer.Ordinal.GetHashCode(Normalized);

    public override string ToString() => Value;
}
