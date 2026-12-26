using Cmdb.Application.Audit;
using Cmdb.Application.Search;
using Cmdb.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Cmdb.Infrastructure.Search;

/// <summary>Reads the audit log with provider-neutral LINQ, newest first.</summary>
internal sealed class EfAuditLogQuery(CmdbDbContext db) : IAuditLogQuery
{
    public async Task<SearchPage<AuditEntryDto>> QueryAsync(AuditLogCriteria criteria, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(criteria);
        var entries = db.AuditLog.AsNoTracking();

        if (criteria.Users.Count > 0)
        {
            var users = criteria.Users.ToList();
            entries = entries.Where(e => users.Contains(e.UserId));
        }

        if (criteria.Actions.Count > 0)
        {
            var actions = criteria.Actions.ToList();
            entries = entries.Where(e => actions.Contains(e.Action));
        }

        if (criteria.ExcludedActions.Count > 0)
        {
            var excluded = criteria.ExcludedActions.ToList();
            entries = entries.Where(e => !excluded.Contains(e.Action));
        }

        if (criteria.ItemTypes.Count > 0)
        {
            var types = criteria.ItemTypes.ToList();
            entries = entries.Where(e => types.Contains(e.ItemType));
        }

        if (criteria.From is { } from)
        {
            var start = new DateTimeOffset(from.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
            entries = entries.Where(e => e.At >= start);
        }

        // The last possible date has no next day to stop before, and needs no upper bound anyway.
        if (criteria.To is { } to && to != DateOnly.MaxValue)
        {
            var end = new DateTimeOffset(to.AddDays(1).ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
            entries = entries.Where(e => e.At < end);
        }

        if (criteria.VirtualMachineId is { } vmId)
        {
            entries = entries.Where(e => e.VirtualMachineId == vmId);
        }

        if (criteria.ItemId is { } itemId)
        {
            entries = entries.Where(e => e.ItemId == itemId);
        }

        var total = await entries.CountAsync(cancellationToken).ConfigureAwait(false);
        var rows = await (
                from e in entries
                join u in db.Users on e.UserId equals u.Id
                orderby e.At descending, e.Id descending
                select new { Entry = e, u.DisplayName })
            .Skip((criteria.Page - 1) * criteria.PageSize)
            .Take(criteria.PageSize)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var items = rows
            .Select(r => new AuditEntryDto(
                r.Entry.Id.Value, r.Entry.At, r.Entry.UserId.Value, r.DisplayName, r.Entry.IsVerified, r.Entry.Action, r.Entry.ItemType,
                r.Entry.ItemId, r.Entry.ItemName, r.Entry.VirtualMachineId, r.Entry.Summary))
            .ToList();
        return new SearchPage<AuditEntryDto>(items, total);
    }
}
