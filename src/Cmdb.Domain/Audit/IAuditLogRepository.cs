namespace Cmdb.Domain.Audit;

/// <summary>Appends audit entries. Saved by the unit of work together with the change they describe. There is no update or delete.</summary>
public interface IAuditLogRepository
{
    void Add(AuditEntry entry);
}
