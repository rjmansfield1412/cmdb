using Cmdb.Domain.Common;

namespace Cmdb.Domain.Inventory;

/// <summary>When a change was made and the name of the person who made it (as text: Inventory knows nothing of users).</summary>
public sealed record ChangeStamp(DateTimeOffset At, string By);

/// <summary>
/// Something that changed underneath an application, so its record may now be wrong. It stays until a person
/// marks it as reviewed. Part of the <see cref="BusinessApplication"/> aggregate.
/// </summary>
public sealed class ReviewReason : Entity<ReviewReasonId>
{
    public const int WhatMaxLength = 1000;
    public const int ByMaxLength = 200;

    internal ReviewReason(ReviewReasonId id, string what, ChangeStamp change)
        : base(id)
    {
        What = Guard.Required(what, WhatMaxLength, "Review reason");
        At = change.At.ToUniversalTime();
        By = Guard.Required(change.By, ByMaxLength, "Name of the person who made the change");
    }

    // For the persistence layer.
    private ReviewReason()
        : base(default)
    {
        What = string.Empty;
        By = string.Empty;
    }

    public DateTimeOffset At { get; private set; }

    public string By { get; private set; }

    /// <summary>What happened, for example "vm-db01 was deleted. Database has no VMs left in Production."</summary>
    public string What { get; private set; }
}
