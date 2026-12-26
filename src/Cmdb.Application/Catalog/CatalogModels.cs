using Cmdb.Domain.Catalog;

namespace Cmdb.Application.Catalog;

public sealed record OsEntryDto(
    Guid Id,
    OsFamily Family,
    string Vendor,
    string Name,
    string? Edition,
    string MajorVersion,
    string? MinorVersion,
    DateOnly? EolDate,
    string DisplayName)
{
    internal static OsEntryDto From(OsCatalogEntry entry) =>
        new(entry.Id.Value, entry.Family, entry.Vendor, entry.Name, entry.Edition, entry.MajorVersion, entry.MinorVersion, entry.EolDate, entry.DisplayName);
}

/// <summary>The fields a user supplies when creating or editing an OS catalogue entry.</summary>
public sealed record OsEntryInput(
    OsFamily Family,
    string? Vendor,
    string? Name,
    string? Edition,
    string? MajorVersion,
    string? MinorVersion,
    DateOnly? EolDate)
{
    internal OsReleaseDetails ToDetails() =>
        new(Family, Vendor ?? string.Empty, Name ?? string.Empty, Edition, MajorVersion ?? string.Empty, MinorVersion, EolDate);
}

public sealed record ProductDto(Guid Id, string? Vendor, string Name, ProductType Type)
{
    internal static ProductDto From(ProductCatalogEntry entry) => new(entry.Id.Value, entry.Vendor, entry.Name, entry.Type);
}

/// <summary>How many virtual machines and applications refer to a catalogue entry, to warn people before they edit it.</summary>
public sealed record CatalogUsageDto(int VirtualMachines, int Applications);

public sealed record TeamDto(Guid Id, string Name, string? Description)
{
    internal static TeamDto From(Team team) => new(team.Id.Value, team.Name.Value, team.Description);
}

/// <summary>The team that owns a virtual machine or application.</summary>
public sealed record TeamReferenceDto(Guid Id, string Name)
{
    internal static async Task<TeamReferenceDto?> ReadAsync(ITeamRepository teams, TeamId? ownerId, CancellationToken cancellationToken)
    {
        if (ownerId is not { } id)
        {
            return null;
        }

        var team = await teams.GetByIdAsync(id, cancellationToken).ConfigureAwait(false);
        return new TeamReferenceDto(id.Value, team?.Name.Value ?? id.ToString());
    }
}

/// <summary>The fields a user supplies when creating or editing a team.</summary>
public sealed record TeamInput(string? Name, string? Description);

/// <summary>The fields a user supplies when creating or editing a product catalogue entry.</summary>
public sealed record ProductInput(string? Vendor, string? Name, ProductType Type)
{
    internal ProductDetails ToDetails() => new(Vendor, Name ?? string.Empty, Type);
}
