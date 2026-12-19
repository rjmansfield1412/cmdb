using Cmdb.Domain.Common;

namespace Cmdb.Domain.Inventory;

/// <summary>The unique, human-readable name of an availability zone. Compared case-insensitively.</summary>
public sealed record AvailabilityZoneName
{
    public const int MaxLength = 64;

    private AvailabilityZoneName(string value) => Value = value;

    public string Value { get; }

    /// <summary>Upper-case form used for case-insensitive equality and unique indexes.</summary>
    public string Normalized => Value.ToUpperInvariant();

    public static AvailabilityZoneName Create(string? value) =>
        new(Guard.Required(value, MaxLength, "Availability zone name"));

    public bool Equals(AvailabilityZoneName? other) =>
        other is not null && string.Equals(Value, other.Value, StringComparison.OrdinalIgnoreCase);

    public override int GetHashCode() => StringComparer.OrdinalIgnoreCase.GetHashCode(Value);

    public override string ToString() => Value;
}
