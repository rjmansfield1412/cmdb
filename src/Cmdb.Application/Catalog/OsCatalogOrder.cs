using Cmdb.Domain.Catalog;

namespace Cmdb.Application.Catalog;

/// <summary>
/// Display order for the OS catalogue: family (in the order OsFamily lists them), vendor, name, edition, then major and minor version.
/// Versions that are whole numbers compare numerically (9 before 10); others compare as text.
/// </summary>
internal sealed class OsCatalogOrder : IComparer<OsCatalogEntry>
{
    public static OsCatalogOrder Instance { get; } = new();

    public int Compare(OsCatalogEntry? x, OsCatalogEntry? y)
    {
        if (ReferenceEquals(x, y))
        {
            return 0;
        }

        if (x is null)
        {
            return -1;
        }

        if (y is null)
        {
            return 1;
        }

        var result = x.Family.CompareTo(y.Family);
        if (result == 0)
        {
            result = StringComparer.OrdinalIgnoreCase.Compare(x.Vendor, y.Vendor);
        }

        if (result == 0)
        {
            result = StringComparer.OrdinalIgnoreCase.Compare(x.Name, y.Name);
        }

        if (result == 0)
        {
            result = StringComparer.OrdinalIgnoreCase.Compare(x.Edition, y.Edition);
        }

        if (result == 0)
        {
            result = CompareVersionPart(x.MajorVersion, y.MajorVersion);
        }

        return result == 0 ? CompareVersionPart(x.MinorVersion, y.MinorVersion) : result;
    }

    internal static int CompareVersionPart(string? x, string? y)
    {
        if (long.TryParse(x, out var a) && long.TryParse(y, out var b))
        {
            return a.CompareTo(b);
        }

        return StringComparer.OrdinalIgnoreCase.Compare(x, y);
    }
}
