using System.Text.RegularExpressions;
using Cmdb.Domain.Common;

namespace Cmdb.Domain.Inventory;

/// <summary>
/// The unique name of a virtual machine. Letters, digits, hyphen, underscore and dot;
/// starts with a letter or digit; at most 63 characters. Compared case-insensitively.
/// </summary>
public sealed partial record MachineName
{
    public const int MaxLength = 63;

    private MachineName(string value) => Value = value;

    public string Value { get; }

    /// <summary>Upper-case form used for case-insensitive equality and unique indexes.</summary>
    public string Normalized => Value.ToUpperInvariant();

    public static MachineName Create(string? value)
    {
        var trimmed = Guard.Required(value, MaxLength, "Machine name");
        if (!ValidName().IsMatch(trimmed))
        {
            throw new DomainException(
                $"Machine name '{trimmed}' is invalid. Use letters, digits, '-', '_' or '.', starting with a letter or digit.");
        }

        return new MachineName(trimmed);
    }

    public bool Equals(MachineName? other) =>
        other is not null && string.Equals(Value, other.Value, StringComparison.OrdinalIgnoreCase);

    public override int GetHashCode() => StringComparer.OrdinalIgnoreCase.GetHashCode(Value);

    public override string ToString() => Value;

    [GeneratedRegex("^[A-Za-z0-9][A-Za-z0-9._-]*$")]
    private static partial Regex ValidName();
}
