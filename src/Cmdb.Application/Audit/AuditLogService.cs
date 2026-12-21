using Cmdb.Domain.Audit;
using Cmdb.Domain.Identity;
using Cmdb.Domain.Inventory;

namespace Cmdb.Application.Audit;

/// <summary>Reads the audit log and VM histories.</summary>
public sealed class AuditLogService(IAuditLogQuery query, IVirtualMachineRepository virtualMachines)
{
    public const int DefaultPageSize = 50;
    public const int MaxPageSize = 200;
    public const int MaxPage = 100_000;

    /// <summary>Sign-ins and sign-outs are recorded but hidden until there is an administrator role.</summary>
    private static readonly AuditAction[] HiddenActions = [AuditAction.SignedIn, AuditAction.SignedOut];

    public async Task<AuditLogPage> GetLogAsync(AuditLogQuery request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ValidatePaging(request.Page, request.PageSize);
        if (request.From is { } from && request.To is { } to && from > to)
        {
            throw new RequestValidationException("The 'from' date must not be after the 'to' date.");
        }

        var criteria = new AuditLogCriteria(
            (request.Users ?? []).Select(id => new UserId(id)).ToList(),
            request.Actions ?? [],
            request.ItemTypes ?? [],
            request.From,
            request.To,
            VirtualMachineId: null,
            HiddenActions,
            request.Page,
            request.PageSize);
        return await RunAsync(criteria, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>A VM's own entries and its installed software's entries, newest first.</summary>
    public async Task<AuditLogPage> GetVmHistoryAsync(Guid virtualMachineId, int page = 1, int pageSize = DefaultPageSize, CancellationToken cancellationToken = default)
    {
        ValidatePaging(page, pageSize);
        _ = await virtualMachines.GetByIdAsync(new VirtualMachineId(virtualMachineId), cancellationToken).ConfigureAwait(false)
            ?? throw new NotFoundException($"Virtual machine {virtualMachineId} does not exist.");

        var criteria = new AuditLogCriteria([], [], [], null, null, virtualMachineId, HiddenActions, page, pageSize);
        return await RunAsync(criteria, cancellationToken).ConfigureAwait(false);
    }

    private async Task<AuditLogPage> RunAsync(AuditLogCriteria criteria, CancellationToken cancellationToken)
    {
        var result = await query.QueryAsync(criteria, cancellationToken).ConfigureAwait(false);
        return new AuditLogPage(result.Items, result.TotalCount, criteria.Page, criteria.PageSize);
    }

    private static void ValidatePaging(int page, int pageSize)
    {
        if (page is < 1 or > MaxPage)
        {
            throw new RequestValidationException($"Page must be between 1 and {MaxPage}.");
        }

        if (pageSize is < 1 or > MaxPageSize)
        {
            throw new RequestValidationException($"Page size must be between 1 and {MaxPageSize}.");
        }
    }
}
