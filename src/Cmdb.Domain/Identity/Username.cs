using Cmdb.Domain.Common;

namespace Cmdb.Domain.Identity;

/// <summary>The name a person signs in with, compared case-insensitively (accented letters included). Unique among username-only users.</summary>
public sealed record Username
{
    public const int MaxLength = 100;

    private Username(string value) => Value = value;

    public string Value { get; }

    /// <summary>Upper-case form used for case-insensitive equality and the unique index.</summary>
    public string Normalized => Value.ToUpperInvariant();

    public static Username Create(string? value) => new(Guard.Required(value, MaxLength, "Username"));

    public bool Equals(Username? other) =>
        other is not null && string.Equals(Normalized, other.Normalized, StringComparison.Ordinal);

    public override int GetHashCode() => StringComparer.Ordinal.GetHashCode(Normalized);

    public override string ToString() => Value;
}
