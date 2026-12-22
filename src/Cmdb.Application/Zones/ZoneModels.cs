using System.Text.Json.Serialization;
using Cmdb.Domain.Inventory;

namespace Cmdb.Application.Zones;

public sealed record ZoneDto(Guid Id, string Name, string? Description, string? ExternalDomain)
{
    internal static ZoneDto From(AvailabilityZone zone) => new(zone.Id.Value, zone.Name.Value, zone.Description, zone.ExternalDomain?.Value);
}

/// <summary>The fields a user supplies when creating or editing a zone.</summary>
public sealed record ZoneInput(string? Name, string? Description);

/// <summary>The zone's external domain, such as eu.example.com; null or blank clears it. It must be sent, so a misspelt property can't clear it.</summary>
public sealed record ExternalDomainInput([property: JsonRequired] string? ExternalDomain);
