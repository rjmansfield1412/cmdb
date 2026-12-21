using Cmdb.Domain.Inventory;

namespace Cmdb.Application.Zones;

/// <summary>Use cases for availability zones.</summary>
public sealed class ZoneService(IAvailabilityZoneRepository zones, InventoryRulesService rules, IUnitOfWork unitOfWork)
{
    public async Task<IReadOnlyList<ZoneDto>> ListAsync(CancellationToken cancellationToken = default) =>
        (await zones.ListAsync(cancellationToken).ConfigureAwait(false))
            .OrderBy(z => z.Name.Value, StringComparer.OrdinalIgnoreCase)
            .Select(ZoneDto.From)
            .ToList();

    public async Task<ZoneDto> GetAsync(Guid id, CancellationToken cancellationToken = default) =>
        ZoneDto.From(await LoadAsync(id, cancellationToken).ConfigureAwait(false));

    public async Task<ZoneDto> CreateAsync(ZoneInput input, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(input);
        var name = AvailabilityZoneName.Create(input.Name);
        var zone = AvailabilityZone.Create(name, input.Description);

        await rules.EnsureZoneNameIsAvailableAsync(name, null, cancellationToken).ConfigureAwait(false);
        zones.Add(zone);
        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return ZoneDto.From(zone);
    }

    public async Task<ZoneDto> UpdateAsync(Guid id, ZoneInput input, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(input);
        var zone = await LoadAsync(id, cancellationToken).ConfigureAwait(false);
        var name = AvailabilityZoneName.Create(input.Name);

        await rules.EnsureZoneNameIsAvailableAsync(name, zone.Id, cancellationToken).ConfigureAwait(false);
        zone.Rename(name);
        zone.Describe(input.Description);
        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return ZoneDto.From(zone);
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var zone = await LoadAsync(id, cancellationToken).ConfigureAwait(false);
        await rules.EnsureZoneCanBeDeletedAsync(zone.Id, cancellationToken).ConfigureAwait(false);
        zones.Remove(zone);
        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    private async Task<AvailabilityZone> LoadAsync(Guid id, CancellationToken cancellationToken) =>
        await zones.GetByIdAsync(new AvailabilityZoneId(id), cancellationToken).ConfigureAwait(false)
        ?? throw new NotFoundException($"Availability zone {id} does not exist.");
}
