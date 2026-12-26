namespace Cmdb.Domain.Common;

/// <summary>Small helpers for validating attributes consistently across the domain.</summary>
internal static class Guard
{
    /// <summary>Trims the value and returns it, or throws if it is blank or too long.</summary>
    public static string Required(string? value, int maxLength, string what)
    {
        var trimmed = value?.Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            throw new DomainException($"{what} is required.");
        }

        return MaxLength(trimmed, maxLength, what);
    }

    /// <summary>Trims the value, turning blank into null, or throws if it is too long.</summary>
    public static string? Optional(string? value, int maxLength, string what)
    {
        var trimmed = value?.Trim();
        return string.IsNullOrEmpty(trimmed) ? null : MaxLength(trimmed, maxLength, what);
    }

    /// <summary>
    /// Makes a value from outside fit instead of refusing it: drops control characters, trims, and cuts it to the
    /// longest allowed length without splitting a character. Null when nothing is left.
    /// </summary>
    public static string? Shortened(string? value, int maxLength)
    {
        var text = string.Concat((value ?? string.Empty).Where(c => !char.IsControl(c))).Trim();
        if (text.Length > maxLength)
        {
            text = text[..(char.IsHighSurrogate(text[maxLength - 1]) ? maxLength - 1 : maxLength)].TrimEnd();
        }

        return text.Length == 0 ? null : text;
    }

    /// <summary>Throws unless the value is one of the enum's named members.</summary>
    public static TEnum Defined<TEnum>(TEnum value, string what)
        where TEnum : struct, Enum =>
        Enum.IsDefined(value) ? value
        : EqualityComparer<TEnum>.Default.Equals(value, default) ? throw new DomainException($"{what} is required. Use one of: {string.Join(", ", Enum.GetNames<TEnum>())}.")
        : throw new DomainException($"{what} '{value}' is not one of: {string.Join(", ", Enum.GetNames<TEnum>())}.");

    /// <summary>Throws if a reference to another aggregate is missing (the default id).</summary>
    public static TId Reference<TId>(TId id, string what)
        where TId : struct =>
        EqualityComparer<TId>.Default.Equals(id, default) ? throw new DomainException($"{what} is required.") : id;

    /// <summary>Allows a reference to be absent (null), but not to be the default id, which is a mistake.</summary>
    public static TId? OptionalReference<TId>(TId? id, string what)
        where TId : struct =>
        id is { } value ? Reference(value, what) : null;

    /// <summary>Builds a case-insensitive key from several parts, for uniqueness checks.</summary>
    public static string Key(params string?[] parts) =>
        string.Join('\u001f', parts.Select(p => (p ?? string.Empty).ToUpperInvariant()));

    private static string MaxLength(string value, int maxLength, string what)
    {
        if (value.Length > maxLength)
        {
            throw new DomainException($"{what} must be at most {maxLength} characters.");
        }

        // Control characters have no place in names and would break the separator used by Key().
        return value.Any(char.IsControl)
            ? throw new DomainException($"{what} must not contain control characters.")
            : value;
    }
}
