using Cmdb.Domain.Audit;
using Cmdb.Domain.Identity;

namespace Cmdb.Application.Audit;

public sealed record AuditEntryDto(
    Guid Id,
    DateTimeOffset At,
    Guid UserId,
    string UserDisplayName,
    bool IsVerified,
    AuditAction Action,
    AuditItemType ItemType,
    Guid ItemId,
    string ItemName,
    Guid? VirtualMachineId,
    string Summary);

/// <summary>
/// Audit log filters for the query port. Empty lists mean "any". <see cref="From"/> and <see cref="To"/> are
/// inclusive UTC dates. When <see cref="VirtualMachineId"/> is set, only that VM's entries (and its software's) match;
/// when <see cref="ItemId"/> is set, only that item's own entries do.
/// </summary>
public sealed record AuditLogCriteria(
    IReadOnlyList<UserId> Users,
    IReadOnlyList<AuditAction> Actions,
    IReadOnlyList<AuditItemType> ItemTypes,
    DateOnly? From,
    DateOnly? To,
    Guid? VirtualMachineId,
    Guid? ItemId,
    IReadOnlyList<AuditAction> ExcludedActions,
    int Page,
    int PageSize);

/// <summary>Reads the audit log, newest first. Implemented in Infrastructure.</summary>
public interface IAuditLogQuery
{
    Task<Search.SearchPage<AuditEntryDto>> QueryAsync(AuditLogCriteria criteria, CancellationToken cancellationToken = default);
}

/// <summary>An audit log search as the user asks for it.</summary>
public sealed record AuditLogQuery(
    IReadOnlyList<Guid>? Users = null,
    IReadOnlyList<AuditAction>? Actions = null,
    IReadOnlyList<AuditItemType>? ItemTypes = null,
    DateOnly? From = null,
    DateOnly? To = null,
    int Page = 1,
    int PageSize = AuditLogService.DefaultPageSize);

public sealed record AuditLogPage(IReadOnlyList<AuditEntryDto> Items, int TotalCount, int Page, int PageSize);
