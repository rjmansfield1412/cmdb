using Cmdb.Application.Identity;
using Cmdb.Domain.Audit;
using Cmdb.Domain.Identity;
using Cmdb.Domain.Inventory;

namespace Cmdb.Application.Audit;

/// <summary>Reads the audit log and the histories of VMs and applications.</summary>
public sealed class AuditLogService(IAuditLogQuery query, IVirtualMachineRepository virtualMachines, IApplicationRepository applications, ICurrentUser currentUser)
{
    public const int DefaultPageSize = 50;
    public const int MaxPageSize = 200;
    public const int MaxPage = 100_000;

    /// <summary>Sign-ins and sign-outs, which only an Administrator may see. Histories never include them.</summary>
    private static readonly AuditAction[] SignInActions = [AuditAction.SignedIn, AuditAction.SignedOut];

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
            ItemId: null,
            currentUser.Role == Role.Administrator ? [] : SignInActions,
            request.Page,
            request.PageSize);
        return await RunAsync(criteria, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>A VM's own entries and its installed software's entries, newest first. Still answers after the VM is deleted.</summary>
    public async Task<AuditLogPage> GetVmHistoryAsync(Guid virtualMachineId, int page = 1, int pageSize = DefaultPageSize, CancellationToken cancellationToken = default)
    {
        ValidatePaging(page, pageSize);
        var criteria = new AuditLogCriteria([], [], [], null, null, virtualMachineId, null, SignInActions, page, pageSize);
        var history = await RunAsync(criteria, cancellationToken).ConfigureAwait(false);
        return history.TotalCount > 0 || await virtualMachines.GetByIdAsync(new VirtualMachineId(virtualMachineId), cancellationToken).ConfigureAwait(false) is not null
            ? history
            : throw new NotFoundException($"Virtual machine {virtualMachineId} does not exist.");
    }

    /// <summary>An application's entries, including changes to its components, placements, endpoints and dependencies, newest first. Still answers after it is deleted.</summary>
    public async Task<AuditLogPage> GetApplicationHistoryAsync(Guid applicationId, int page = 1, int pageSize = DefaultPageSize, CancellationToken cancellationToken = default)
    {
        ValidatePaging(page, pageSize);

        // Limited to applications, so the id of something else, such as a zone, is still not found.
        var criteria = new AuditLogCriteria([], [], [AuditItemType.Application], null, null, null, applicationId, SignInActions, page, pageSize);
        var history = await RunAsync(criteria, cancellationToken).ConfigureAwait(false);
        return history.TotalCount > 0 || await applications.GetByIdAsync(new BusinessApplicationId(applicationId), cancellationToken).ConfigureAwait(false) is not null
            ? history
            : throw new NotFoundException($"Application {applicationId} does not exist.");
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
