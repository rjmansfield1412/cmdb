using Cmdb.Application.Identity;
using Cmdb.Domain.Audit;
using Cmdb.Domain.Common;
using Microsoft.Extensions.Time.Testing;

namespace Cmdb.Application.Tests.Audit;

public class SessionServiceTests
{
    private readonly FakeCmdb _db = new();
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 12, 21, 20, 0, 0, TimeSpan.Zero));

    private SessionService Sessions => new(_db, _db, _clock, _db);

    [Fact]
    public async Task First_sign_in_creates_the_user_and_records_it()
    {
        var user = await Sessions.SignInAsync(new SignInInput("rob"));

        Assert.Equal(("rob", "rob"), (user.Username, user.DisplayName));
        Assert.Single(_db.Users);
        var entry = Assert.Single(_db.Audit);
        Assert.Equal((AuditAction.SignedIn, AuditItemType.User, user.Id, user.Id, "rob"), (entry.Action, entry.ItemType, entry.ItemId, entry.UserId.Value, entry.ItemName));
        Assert.Equal(_clock.GetUtcNow(), entry.At);
    }

    [Fact]
    public async Task Signing_in_again_in_another_case_reuses_the_user()
    {
        var first = await Sessions.SignInAsync(new SignInInput("Rob"));
        var second = await Sessions.SignInAsync(new SignInInput("ROB"));

        Assert.Equal(first.Id, second.Id);
        Assert.Single(_db.Users);
        Assert.Equal(2, _db.Audit.Count);
    }

    [Fact]
    public async Task Blank_username_is_rejected_and_nothing_is_saved()
    {
        await Assert.ThrowsAsync<DomainException>(() => Sessions.SignInAsync(new SignInInput(" ")));
        Assert.Equal(0, _db.Saves);
    }

    [Fact]
    public async Task Sign_out_is_recorded()
    {
        var user = await Sessions.SignInAsync(new SignInInput("rob"));

        await Sessions.SignOutAsync(user.Id);

        Assert.Equal(AuditAction.SignedOut, _db.Audit[^1].Action);
    }

    [Fact]
    public async Task Unknown_user_has_no_session() =>
        Assert.Null(await Sessions.GetAsync(Guid.NewGuid()));
}
