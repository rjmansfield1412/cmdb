namespace Cmdb.Domain.Common;

/// <summary>Small helpers for validating text attributes consistently across the domain.</summary>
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

    private static string MaxLength(string value, int maxLength, string what) =>
        value.Length <= maxLength
            ? value
            : throw new DomainException($"{what} must be at most {maxLength} characters.");
}
