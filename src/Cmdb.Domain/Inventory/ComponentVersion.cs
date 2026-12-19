using Cmdb.Domain.Common;

namespace Cmdb.Domain.Inventory;

/// <summary>
/// The version of installed software as the vendor writes it, for example "10.0.17763" or "2019 CU12".
/// Free-form because vendors don't agree on a format. Compared case-insensitively.
/// </summary>
public sealed record ComponentVersion
{
    public const int MaxLength = 64;

    private ComponentVersion(string value) => Value = value;

    public string Value { get; }

    /// <summary>Upper-case form used for case-insensitive equality and unique indexes.</summary>
    public string Normalized => Value.ToUpperInvariant();

    public static ComponentVersion Create(string? value) => new(Guard.Required(value, MaxLength, "Version"));

    public bool Equals(ComponentVersion? other) =>
        other is not null && string.Equals(Value, other.Value, StringComparison.OrdinalIgnoreCase);

    public override int GetHashCode() => StringComparer.OrdinalIgnoreCase.GetHashCode(Value);

    public override string ToString() => Value;
}
