using Cmdb.Domain.Common;

namespace Cmdb.Domain.Inventory;

/// <summary>An application's name, unique within its availability zone. Compared case-insensitively.</summary>
public sealed record ApplicationName
{
    public const int MaxLength = 100;

    private ApplicationName(string value) => Value = value;

    public string Value { get; }

    /// <summary>Upper-case form used for case-insensitive equality and unique indexes.</summary>
    public string Normalized => Value.ToUpperInvariant();

    public static ApplicationName Create(string? value) => new(Guard.Required(value, MaxLength, "Application name"));

    public bool Equals(ApplicationName? other) =>
        other is not null && string.Equals(Value, other.Value, StringComparison.OrdinalIgnoreCase);

    public override int GetHashCode() => StringComparer.OrdinalIgnoreCase.GetHashCode(Value);

    public override string ToString() => Value;
}
