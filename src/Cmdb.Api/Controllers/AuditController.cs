using Cmdb.Application.Audit;
using Cmdb.Domain.Audit;
using Microsoft.AspNetCore.Mvc;

namespace Cmdb.Api.Controllers;

[ApiController]
[Route("api/audit")]
public sealed class AuditController(AuditLogService auditLog) : ControllerBase
{
    /// <summary>The audit log, newest first. Only Administrators get sign-ins and sign-outs; for others, asking for them returns none.</summary>
    /// <param name="user">User ids; repeat for "any of".</param>
    /// <param name="action">Actions; repeat for "any of".</param>
    /// <param name="itemType">Item types; repeat for "any of".</param>
    /// <param name="from">First day (UTC), inclusive.</param>
    /// <param name="to">Last day (UTC), inclusive.</param>
    /// <param name="page">Page number from 1.</param>
    /// <param name="pageSize">1 to 200, default 50.</param>
    /// <param name="cancellationToken">Cancels the query.</param>
    [HttpGet]
    public Task<AuditLogPage> Get(
        [FromQuery] Guid[]? user,
        [FromQuery] AuditAction[]? action,
        [FromQuery] AuditItemType[]? itemType,
        [FromQuery] DateOnly? from,
        [FromQuery] DateOnly? to,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = AuditLogService.DefaultPageSize,
        CancellationToken cancellationToken = default) =>
        auditLog.GetLogAsync(new AuditLogQuery(user, action, itemType, from, to, page, pageSize), cancellationToken);
}
