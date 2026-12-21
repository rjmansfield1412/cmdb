using Cmdb.Application.Audit;
using Cmdb.Domain.Audit;
using Cmdb.Domain.Catalog;
using Cmdb.Domain.Inventory;

namespace Cmdb.Application.Catalog;

/// <summary>Use cases for the OS catalogue.</summary>
public sealed class OsCatalogService(
    IOsCatalogRepository osCatalog,
    CatalogRulesService catalogRules,
    InventoryRulesService inventoryRules,
    IUnitOfWork unitOfWork,
    AuditRecorder audit)
{
    public async Task<IReadOnlyList<OsEntryDto>> ListAsync(CancellationToken cancellationToken = default) =>
        (await osCatalog.ListAsync(cancellationToken).ConfigureAwait(false))
            .Order(OsCatalogOrder.Instance)
            .Select(OsEntryDto.From)
            .ToList();

    public async Task<OsEntryDto> GetAsync(Guid id, CancellationToken cancellationToken = default) =>
        OsEntryDto.From(await LoadAsync(id, cancellationToken).ConfigureAwait(false));

    public async Task<OsEntryDto> CreateAsync(OsEntryInput input, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(input);
        var details = input.ToDetails();
        var entry = OsCatalogEntry.Create(details);

        await catalogRules.EnsureOsEntryIsUniqueAsync(details, null, cancellationToken).ConfigureAwait(false);
        osCatalog.Add(entry);
        Record(AuditAction.Created, entry, "Created");
        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return OsEntryDto.From(entry);
    }

    public async Task<OsEntryDto> UpdateAsync(Guid id, OsEntryInput input, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(input);
        var entry = await LoadAsync(id, cancellationToken).ConfigureAwait(false);
        var details = input.ToDetails();

        // Validates the details before the lookup, so bad input is a 400 rather than a confusing conflict.
        _ = OsCatalogEntry.KeyFor(details);
        await catalogRules.EnsureOsEntryIsUniqueAsync(details, entry.Id, cancellationToken).ConfigureAwait(false);
        entry.Revise(details);
        Record(AuditAction.Updated, entry, "Edited");
        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return OsEntryDto.From(entry);
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var entry = await LoadAsync(id, cancellationToken).ConfigureAwait(false);
        await inventoryRules.EnsureOsEntryCanBeDeletedAsync(entry.Id, cancellationToken).ConfigureAwait(false);
        osCatalog.Remove(entry);
        Record(AuditAction.Deleted, entry, "Deleted");
        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    private void Record(AuditAction action, OsCatalogEntry entry, string summary) =>
        audit.Record(action, AuditItemType.OsCatalogEntry, entry.Id.Value, entry.DisplayName, summary);

    private async Task<OsCatalogEntry> LoadAsync(Guid id, CancellationToken cancellationToken) =>
        await osCatalog.GetByIdAsync(new OsCatalogEntryId(id), cancellationToken).ConfigureAwait(false)
        ?? throw new NotFoundException($"OS catalogue entry {id} does not exist.");
}
