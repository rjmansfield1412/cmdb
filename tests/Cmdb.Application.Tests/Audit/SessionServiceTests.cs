using Cmdb.Application.Identity;
using Cmdb.Domain.Audit;
using Cmdb.Domain.Common;
using Cmdb.Domain.Identity;

namespace Cmdb.Application.Tests.Audit;

public class SessionServiceTests
{
    private const string Issuer = "https://login.example.com";

    private readonly FakeCmdb _db = new();

    private SessionService Sessions => In(SignInMode.UsernameOnly);

    private SessionService SingleSignOn => In(SignInMode.SingleSignOn);

    private SessionService In(SignInMode mode) =>
        new(_db, _db, _db.Clock, _db, _db, new SignInSettings(mode, new RoleGroups(["editors"], ["admins"])));

    private static ProviderSignIn Person(string subject = "1", string username = "rob", string? displayName = "Rob M", string issuer = Issuer, params string[] groups) =>
        new(issuer, subject, username, displayName, groups);

    [Fact]
    public async Task First_sign_in_creates_the_user_and_records_it()
    {
        var user = await Sessions.SignInAsync(new SignInInput("rob"));

        Assert.Equal(("rob", "rob"), (user.Username, user.DisplayName));
        Assert.Single(_db.Users);
        var entry = Assert.Single(_db.Audit);
        Assert.Equal((AuditAction.SignedIn, AuditItemType.User, user.Id, user.Id, "rob"), (entry.Action, entry.ItemType, entry.ItemId, entry.UserId.Value, entry.ItemName));
        Assert.Equal(_db.Clock.GetUtcNow(), entry.At);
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

    [Theory]
    [InlineData(SignInMode.UsernameOnly, Role.Administrator)]
    [InlineData(SignInMode.ReadOnlyFallback, Role.Reader)]
    public async Task With_only_a_username_the_mode_decides_the_role_and_nobody_is_verified(SignInMode mode, Role role)
    {
        var session = await In(mode).SignInAsync(new SignInInput("rob"));

        Assert.Equal((role, false), (session.Role, session.IsVerified));
        Assert.False(Assert.Single(_db.Audit).IsVerified);
    }

    [Fact]
    public async Task In_single_sign_on_mode_a_username_is_not_enough()
    {
        await Assert.ThrowsAsync<NotFoundException>(() => SingleSignOn.SignInAsync(new SignInInput("rob")));
        Assert.Equal((0, 0), (_db.Users.Count, _db.Saves));
    }

    [Theory]
    [InlineData(SignInMode.UsernameOnly)]
    [InlineData(SignInMode.ReadOnlyFallback)]
    public async Task In_the_other_modes_the_provider_is_not_accepted(SignInMode mode)
    {
        await Assert.ThrowsAsync<NotFoundException>(() => In(mode).SignInWithProviderAsync(Person(groups: "admins")));
        Assert.Equal((0, 0), (_db.Users.Count, _db.Saves));
    }

    [Fact]
    public async Task The_providers_groups_decide_the_role_at_each_sign_in()
    {
        var first = await SingleSignOn.SignInWithProviderAsync(Person(groups: ["sales", "admins"]));
        var second = await SingleSignOn.SignInWithProviderAsync(Person(groups: ["editors"]));
        var third = await SingleSignOn.SignInWithProviderAsync(Person());

        Assert.Equal([Role.Administrator, Role.Editor, Role.Reader], new[] { first.Role, second.Role, third.Role });
        Assert.All(_db.Audit, e => Assert.Equal((AuditAction.SignedIn, true), (e.Action, e.IsVerified)));
        Assert.True(first.IsVerified);
    }

    [Fact]
    public async Task Someone_renamed_at_the_provider_keeps_their_record()
    {
        var before = await SingleSignOn.SignInWithProviderAsync(Person(username: "rob", displayName: "Rob M"));
        var after = await SingleSignOn.SignInWithProviderAsync(Person(username: "robert", displayName: "Robert M"));

        Assert.Equal((before.Id, "robert", "Robert M"), (after.Id, after.Username, after.DisplayName));
        Assert.Equal("Robert M", Assert.Single(_db.Users).DisplayName);
    }

    [Fact]
    public async Task Someone_given_a_former_colleagues_username_gets_a_new_record()
    {
        var leaver = await SingleSignOn.SignInWithProviderAsync(Person(subject: "1", username: "rob"));
        var joiner = await SingleSignOn.SignInWithProviderAsync(Person(subject: "2", username: "rob"));
        var elsewhere = await SingleSignOn.SignInWithProviderAsync(Person(subject: "1", username: "rob", issuer: "https://other.example.com"));

        Assert.Equal(3, new[] { leaver.Id, joiner.Id, elsewhere.Id }.Distinct().Count());
    }

    [Fact]
    public async Task Username_only_and_single_sign_on_records_are_never_joined()
    {
        var typed = await Sessions.SignInAsync(new SignInInput("rob"));
        var verified = await SingleSignOn.SignInWithProviderAsync(Person(username: "rob"));
        var typedAgain = await In(SignInMode.ReadOnlyFallback).SignInAsync(new SignInInput("rob"));

        Assert.NotEqual(typed.Id, verified.Id);
        Assert.Equal(typed.Id, typedAgain.Id);
        Assert.Equal([false, true], (await new UserService(_db).ListAsync()).Select(u => u.IsVerified).Order());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Sign_out_is_recorded_with_whether_the_sign_in_was_verified(bool verified)
    {
        var user = await Sessions.SignInAsync(new SignInInput("rob"));
        _db.UserId = new UserId(user.Id);
        _db.IsVerified = verified;

        await Sessions.SignOutAsync();

        Assert.Equal((AuditAction.SignedOut, verified), (_db.Audit[^1].Action, _db.Audit[^1].IsVerified));
    }

    [Fact]
    public async Task The_current_session_carries_the_role_and_verification_of_the_sign_in()
    {
        var user = await Sessions.SignInAsync(new SignInInput("rob"));
        _db.UserId = new UserId(user.Id);
        (_db.Role, _db.IsVerified) = (Role.Editor, true);

        Assert.Equal(new SessionDto(user.Id, "rob", "rob", Role.Editor, true), await Sessions.GetCurrentAsync());
    }

    [Fact]
    public async Task Unknown_user_has_no_session()
    {
        Assert.False(await Sessions.UserExistsAsync(Guid.NewGuid()));
        Assert.Null(await Sessions.GetCurrentAsync());
    }
}
