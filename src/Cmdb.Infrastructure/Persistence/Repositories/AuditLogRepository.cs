using Cmdb.Domain.Audit;

namespace Cmdb.Infrastructure.Persistence.Repositories;

internal sealed class AuditLogRepository(CmdbDbContext db) : IAuditLogRepository
{
    public void Add(AuditEntry entry) => db.AuditLog.Add(entry);
}
