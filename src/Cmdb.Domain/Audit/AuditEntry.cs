using Cmdb.Domain.Common;
using Cmdb.Domain.Identity;

namespace Cmdb.Domain.Audit;

/// <summary>Identity of an <see cref="AuditEntry"/>.</summary>
public readonly record struct AuditEntryId(Guid Value)
{
    public static AuditEntryId New() => new(Guid.CreateVersion7());

    public override string ToString() => Value.ToString();
}

/// <summary>What happened.</summary>
public enum AuditAction
{
    SignedIn = 1,
    SignedOut = 2,
    Created = 3,
    Updated = 4,
    Deleted = 5,
}

/// <summary>What kind of item it happened to.</summary>
public enum AuditItemType
{
    User = 1,
    VirtualMachine = 2,
    InstalledSoftware = 3,
    AvailabilityZone = 4,
    OsCatalogEntry = 5,
    ProductCatalogEntry = 6,
    Application = 7,
    Team = 8,
}

/// <summary>
/// One line of the audit log: who did what to which item, and when. Aggregate root of the Audit context.
/// Append-only: there is no way to change or remove an entry. The item's name is copied at the time, so the
/// log still reads well after the item is renamed or deleted. No old or new values are kept yet.
/// </summary>
public sealed class AuditEntry : AggregateRoot<AuditEntryId>
{
    public const int ItemNameMaxLength = 400;

    /// <summary>Room for "Renamed from X to Y" with the two longest catalogue names.</summary>
    public const int SummaryMaxLength = 700;

    private AuditEntry(AuditEntryId id)
        : base(id)
    {
    }

    public DateTimeOffset At { get; private set; }

    public UserId UserId { get; private set; }

    /// <summary>
    /// True when the identity provider had confirmed who the user was. Kept as it was at the time, so checking
    /// passwords later can't turn old entries into verified ones.
    /// </summary>
    public bool IsVerified { get; private set; }

    public AuditAction Action { get; private set; }

    public AuditItemType ItemType { get; private set; }

    public Guid ItemId { get; private set; }

    public string ItemName { get; private set; } = string.Empty;

    /// <summary>The VM the item belongs to (the VM itself, or the VM its installed software is on), so a VM's history can include its software.</summary>
    public Guid? VirtualMachineId { get; private set; }

    /// <summary>What kind of change it was, for example "Renamed" or "Installed Redis 7.2.4".</summary>
    public string Summary { get; private set; } = string.Empty;

    public static AuditEntry Record(
        DateTimeOffset at,
        UserId userId,
        bool isVerified,
        AuditAction action,
        AuditItemType itemType,
        Guid itemId,
        string? itemName,
        Guid? virtualMachineId,
        string? summary)
    {
        var entry = new AuditEntry(AuditEntryId.New())
        {
            At = at.ToUniversalTime(),
            UserId = Guard.Reference(userId, "User"),
            IsVerified = isVerified,
            Action = Guard.Defined(action, "Audit action"),
            ItemType = Guard.Defined(itemType, "Audit item type"),
            ItemId = itemId == Guid.Empty ? throw new DomainException("Audit item id is required.") : itemId,
            ItemName = Guard.Required(itemName, ItemNameMaxLength, "Audit item name"),
            VirtualMachineId = virtualMachineId == Guid.Empty ? null : virtualMachineId,
            Summary = Guard.Required(summary, SummaryMaxLength, "Audit summary"),
        };
        return entry;
    }
}
