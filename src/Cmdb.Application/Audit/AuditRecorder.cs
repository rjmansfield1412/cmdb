using Cmdb.Application.Identity;
using Cmdb.Domain.Audit;

namespace Cmdb.Application.Audit;

/// <summary>
/// Adds an audit entry for the signed-in user. Use cases call it after every rule has passed and just before
/// they save, so the entry is saved in the same transaction as the change, and a failed change records nothing.
/// </summary>
public sealed class AuditRecorder(IAuditLogRepository auditLog, ICurrentUser currentUser, TimeProvider clock)
{
    /// <summary>Says what an edit did to a catalogue entry. A new name changes what every item using the entry shows, so both names are kept.</summary>
    public static string EditSummary(string oldName, string newName) =>
        string.Equals(oldName, newName, StringComparison.Ordinal) ? "Edited" : $"Renamed from {oldName} to {newName}";

    public void Record(AuditAction action, AuditItemType itemType, Guid itemId, string itemName, string summary, Guid? virtualMachineId = null)
    {
        var userId = currentUser.UserId
            ?? throw new InvalidOperationException("A change was made with nobody signed in. Every changing endpoint must require a signed-in user.");
        auditLog.Add(AuditEntry.Record(clock.GetUtcNow(), userId, currentUser.IsVerified, action, itemType, itemId, itemName, virtualMachineId, summary));
    }
}
