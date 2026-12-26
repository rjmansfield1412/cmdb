using Cmdb.Application.Audit;
using Cmdb.Domain.Audit;
using Cmdb.Domain.Catalog;
using Cmdb.Domain.Inventory;

namespace Cmdb.Application.Catalog;

/// <summary>Use cases for the product catalogue.</summary>
public sealed class ProductCatalogService(
    IProductCatalogRepository productCatalog,
    IVirtualMachineRepository virtualMachines,
    IApplicationRepository applications,
    CatalogRulesService catalogRules,
    InventoryRulesService inventoryRules,
    IUnitOfWork unitOfWork,
    AuditRecorder audit)
{
    /// <param name="type">Only products of this type, or all products when null.</param>
    /// <param name="cancellationToken">Cancels the query.</param>
    public async Task<IReadOnlyList<ProductDto>> ListAsync(ProductType? type = null, CancellationToken cancellationToken = default) =>
        (await productCatalog.ListAsync(cancellationToken).ConfigureAwait(false))
            .Where(p => type is null || p.Type == type)
            .OrderBy(p => p.Vendor ?? string.Empty, StringComparer.OrdinalIgnoreCase)
            .ThenBy(p => p.Name, StringComparer.OrdinalIgnoreCase)
            .Select(ProductDto.From)
            .ToList();

    public async Task<ProductDto> GetAsync(Guid id, CancellationToken cancellationToken = default) =>
        ProductDto.From(await LoadAsync(id, cancellationToken).ConfigureAwait(false));

    /// <summary>How many VMs have the product installed, and how many applications have a component that uses it.</summary>
    public async Task<CatalogUsageDto> GetUsageAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var entry = await LoadAsync(id, cancellationToken).ConfigureAwait(false);
        return new CatalogUsageDto(
            await virtualMachines.CountWithProductAsync(entry.Id, cancellationToken).ConfigureAwait(false),
            await applications.CountWithProductAsync(entry.Id, cancellationToken).ConfigureAwait(false));
    }

    public async Task<ProductDto> CreateAsync(ProductInput input, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(input);
        var details = input.ToDetails();
        var entry = ProductCatalogEntry.Create(details);

        await catalogRules.EnsureProductIsUniqueAsync(details, null, cancellationToken).ConfigureAwait(false);
        productCatalog.Add(entry);
        Record(AuditAction.Created, entry, "Created");
        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return ProductDto.From(entry);
    }

    public async Task<ProductDto> UpdateAsync(Guid id, ProductInput input, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(input);
        var entry = await LoadAsync(id, cancellationToken).ConfigureAwait(false);
        var details = input.ToDetails();

        // Validates the details before the lookup, so bad input is a 400 rather than a confusing conflict.
        _ = ProductCatalogEntry.KeyFor(details);
        await catalogRules.EnsureProductIsUniqueAsync(details, entry.Id, cancellationToken).ConfigureAwait(false);
        var before = entry.Name;
        entry.Revise(details);
        Record(AuditAction.Updated, entry, AuditRecorder.EditSummary(before, entry.Name));
        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return ProductDto.From(entry);
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var entry = await LoadAsync(id, cancellationToken).ConfigureAwait(false);
        await inventoryRules.EnsureProductCanBeDeletedAsync(entry.Id, cancellationToken).ConfigureAwait(false);
        productCatalog.Remove(entry);
        Record(AuditAction.Deleted, entry, "Deleted");
        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    private void Record(AuditAction action, ProductCatalogEntry entry, string summary) =>
        audit.Record(action, AuditItemType.ProductCatalogEntry, entry.Id.Value, entry.Name, summary);

    private async Task<ProductCatalogEntry> LoadAsync(Guid id, CancellationToken cancellationToken) =>
        await productCatalog.GetByIdAsync(new ProductCatalogEntryId(id), cancellationToken).ConfigureAwait(false)
        ?? throw new NotFoundException($"Product catalogue entry {id} does not exist.");
}
