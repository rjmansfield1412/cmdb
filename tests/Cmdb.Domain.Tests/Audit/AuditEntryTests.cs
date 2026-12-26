using Cmdb.Domain.Audit;
using Cmdb.Domain.Common;
using Cmdb.Domain.Identity;

namespace Cmdb.Domain.Tests.Audit;

public class AuditEntryTests
{
    private static readonly UserId Rob = UserId.New();
    private static readonly DateTimeOffset Now = new(2026, 12, 21, 20, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Records_who_did_what_to_which_item_and_when()
    {
        var vmId = Guid.NewGuid();
        var softwareId = Guid.NewGuid();

        var entry = AuditEntry.Record(Now, Rob, true, AuditAction.Created, AuditItemType.InstalledSoftware, softwareId, " Redis 7.2.4 ", vmId, "Installed Redis 7.2.4");

        Assert.NotEqual(default, entry.Id);
        Assert.Equal((Now, Rob, AuditAction.Created, AuditItemType.InstalledSoftware), (entry.At, entry.UserId, entry.Action, entry.ItemType));
        Assert.Equal((softwareId, "Redis 7.2.4", vmId, "Installed Redis 7.2.4"), (entry.ItemId, entry.ItemName, entry.VirtualMachineId, entry.Summary));
    }

    [Fact]
    public void Time_is_stored_in_utc()
    {
        var local = new DateTimeOffset(2026, 12, 21, 21, 0, 0, TimeSpan.FromHours(1));

        var entry = AuditEntry.Record(local, Rob, true, AuditAction.SignedIn, AuditItemType.User, Rob.Value, "rob", null, "Signed in");

        Assert.Equal(TimeSpan.Zero, entry.At.Offset);
        Assert.Equal(local, entry.At);
    }

    [Fact]
    public void User_item_id_name_and_summary_are_required()
    {
        Assert.Throws<DomainException>(() => AuditEntry.Record(Now, default, true, AuditAction.Updated, AuditItemType.AvailabilityZone, Guid.NewGuid(), "UK", null, "Renamed"));
        Assert.Throws<DomainException>(() => AuditEntry.Record(Now, Rob, true, AuditAction.Updated, AuditItemType.AvailabilityZone, Guid.Empty, "UK", null, "Renamed"));
        Assert.Throws<DomainException>(() => AuditEntry.Record(Now, Rob, true, AuditAction.Updated, AuditItemType.AvailabilityZone, Guid.NewGuid(), " ", null, "Renamed"));
        Assert.Throws<DomainException>(() => AuditEntry.Record(Now, Rob, true, AuditAction.Updated, AuditItemType.AvailabilityZone, Guid.NewGuid(), "UK", null, ""));
    }

    [Fact]
    public void Action_and_item_type_must_be_known_values()
    {
        Assert.Throws<DomainException>(() => AuditEntry.Record(Now, Rob, true, (AuditAction)0, AuditItemType.User, Guid.NewGuid(), "x", null, "x"));
        Assert.Throws<DomainException>(() => AuditEntry.Record(Now, Rob, true, AuditAction.Created, (AuditItemType)0, Guid.NewGuid(), "x", null, "x"));
    }

    [Fact]
    public void Long_names_are_rejected()
    {
        Assert.Throws<DomainException>(() => AuditEntry.Record(Now, Rob, true, AuditAction.Created, AuditItemType.User, Guid.NewGuid(), new string('x', AuditEntry.ItemNameMaxLength + 1), null, "x"));
        Assert.Throws<DomainException>(() => AuditEntry.Record(Now, Rob, true, AuditAction.Created, AuditItemType.User, Guid.NewGuid(), "x", null, new string('x', AuditEntry.SummaryMaxLength + 1)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Records_whether_the_sign_in_was_verified(bool verified) =>
        Assert.Equal(verified, AuditEntry.Record(Now, Rob, verified, AuditAction.Updated, AuditItemType.Team, Guid.NewGuid(), "x", null, "x").IsVerified);
}
