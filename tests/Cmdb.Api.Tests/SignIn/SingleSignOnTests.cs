using System.Net;
using Cmdb.Domain.Audit;
using Microsoft.Extensions.Time.Testing;

namespace Cmdb.Api.Tests.SignIn;

/// <summary>Single sign-on from end to end, against the stand-in provider.</summary>
public sealed class SingleSignOnTests : IDisposable
{
    private readonly CmdbApiFactory _server = new();
    private readonly FakeTimeProvider _clock = new(DateTimeOffset.UtcNow);
    private readonly SignInApp _app;

    public SingleSignOnTests() => _app = new SignInApp(_server, "SingleSignOn", _clock);

    public void Dispose()
    {
        _app.Dispose();
        _server.Dispose();
    }

    private static IEnumerable<string> SetCookies(HttpResponseMessage response) =>
        response.Headers.TryGetValues("Set-Cookie", out var values) ? values : [];

    private static bool SetsSession(HttpResponseMessage response) =>
        SetCookies(response).Any(c => c.StartsWith("cmdb.session=", StringComparison.Ordinal) && !c.StartsWith("cmdb.session=;", StringComparison.Ordinal));

    /// <summary>The browser goes back to the sign-in page, and nothing was signed in or saved.</summary>
    private async Task AssertRefusedAsync(HttpResponseMessage response, string error)
    {
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.StartsWith($"/sign-in?error={error}", response.Headers.Location!.OriginalString, StringComparison.Ordinal);
        Assert.False(SetsSession(response));
        var (users, audit) = await _app.StoredAsync();
        Assert.Empty(users);
        Assert.Empty(audit);
    }

    [Fact]
    public async Task Someone_signs_in_through_the_provider_and_lands_on_the_page_they_asked_for()
    {
        var browser = _app.Browser();

        using var response = await _app.SignInAsync(browser, new Person("1", "rob@example.com", "Rob M", "sales", SignInApp.EditorGroup), "/virtual-machines?q=web 01&page=2");

        Assert.Equal("/virtual-machines?q=web%2001&page=2", response.Headers.Location!.OriginalString);
        var session = await new ApiClient(browser, null).GetAsync("/api/session");
        Assert.Equal(("rob@example.com", "Rob M", "Editor", true),
            (session.GetProperty("username").GetString(), session.GetProperty("displayName").GetString(), session.GetProperty("role").GetString(), session.GetProperty("isVerified").GetBoolean()));
        var entry = Assert.Single((await _app.StoredAsync()).Audit);
        Assert.Equal((AuditAction.SignedIn, true), (entry.Action, entry.IsVerified));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("https://evil.example")]
    [InlineData("//evil.example")]
    [InlineData("/\t/evil.example")]
    [InlineData("/\n/evil.example")]
    [InlineData("/\\evil.example")]
    [InlineData("\\\\evil.example")]
    [InlineData("/.//evil.example")]
    [InlineData("javascript:alert(1)")]
    [InlineData("virtual-machines")]
    [InlineData("/sign-in?returnTo=/x")]
    public async Task A_return_address_outside_the_cmdb_is_ignored(string? returnTo)
    {
        using var response = await _app.SignInAsync(_app.Browser(), new Person("1", "rob"), returnTo);

        Assert.Equal("/", response.Headers.Location!.OriginalString);
        Assert.True(SetsSession(response));
    }

    [Fact]
    public async Task A_very_long_return_address_is_ignored_so_the_providers_address_stays_short_enough()
    {
        using var response = await _app.SignInAsync(_app.Browser(), new Person("1", "rob"), "/virtual-machines?q=" + new string('x', 3000));

        Assert.Equal("/", response.Headers.Location!.OriginalString);
    }

    [Fact]
    public async Task Cookies_are_http_only_secure_and_never_sent_along_by_other_sites_requests()
    {
        var browser = _app.Browser();
        using var start = await browser.GetAsync(SignInApp.Path("/api/session/sso"));
        using var end = await browser.GetAsync(_app.Provider.SignIn(start.Headers.Location!, new Person("1", "rob")));

        // The provider sends the browser back from another site, so these two need Lax. They work once, for this flow only.
        var flow = SetCookies(start).ToList();
        Assert.Equal(2, flow.Count);
        Assert.All(flow, c =>
        {
            Assert.Contains("samesite=lax", c, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("path=/api/session/sso/callback", c, StringComparison.OrdinalIgnoreCase);
        });
        var session = SetCookies(end).Single(c => c.StartsWith("cmdb.session=", StringComparison.Ordinal));
        Assert.Contains("samesite=strict", session, StringComparison.OrdinalIgnoreCase);
        Assert.All(flow.Append(session), c =>
        {
            Assert.Contains("secure", c, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("httponly", c, StringComparison.OrdinalIgnoreCase);
        });
    }

    [Fact]
    public async Task The_provider_is_told_the_callback_address_and_asked_for_nothing_extra()
    {
        using var response = await _app.SignInAsync(_app.Browser(), new Person("1", "rob"));

        Assert.Equal("https://localhost/api/session/sso/callback", _app.Provider.LastRequest["redirect_uri"]);
        Assert.Equal("openid profile", _app.Provider.LastRequest["scope"]);
    }

    [Fact]
    public async Task Someone_renamed_keeps_their_record_and_someone_given_the_old_name_gets_a_new_one()
    {
        var before = ApiClient.Id(await (await _app.AsAsync(new Person("1", "rob"))).GetAsync("/api/session"));
        var renamed = await (await _app.AsAsync(new Person("1", "robert"))).GetAsync("/api/session");
        var joiner = ApiClient.Id(await (await _app.AsAsync(new Person("2", "rob"))).GetAsync("/api/session"));

        Assert.Equal((before, "robert"), (ApiClient.Id(renamed), renamed.GetProperty("username").GetString()));
        Assert.NotEqual(before, joiner);
    }

    [Fact]
    public async Task Username_only_and_single_sign_on_records_with_the_same_name_stay_separate()
    {
        using var usernameOnly = new SignInApp(_server, "UsernameOnly");
        await new ApiClient(usernameOnly.Browser(), "rob").GetAsync("/api/session");

        var users = (await (await _app.AsAsync(new Person("1", "rob"))).GetAsync("/api/users")).EnumerateArray().ToList();

        Assert.Equal(2, users.Count);
        Assert.All(users, u => Assert.Equal("rob", u.GetProperty("username").GetString()));
        Assert.Equal([false, true], users.Select(u => u.GetProperty("isVerified").GetBoolean()).Order());
    }

    [Theory]
    [InlineData("Reader")]
    [InlineData("Reader", "sales", "CMDB-ADMINS")]
    [InlineData("Editor", "sales", "cmdb-editors")]
    [InlineData("Administrator", "cmdb-editors", "cmdb-admins")]
    public async Task Groups_decide_the_role(string role, params string[] groups) =>
        Assert.Equal(role, (await (await _app.AsAsync(new Person("1", "rob", null, groups))).GetAsync("/api/session")).GetProperty("role").GetString());

    [Theory]
    [InlineData("hasgroups", "true")]
    [InlineData("_claim_names", """{"groups":"src1"}""")]
    public async Task Entras_group_limit_gives_reader_and_a_warning(string claim, string json)
    {
        _app.Provider.ChangeClaims = claims => claims[claim] = System.Text.Json.JsonDocument.Parse(json).RootElement;

        var session = await (await _app.AsAsync(new Person("1", "rob"))).GetAsync("/api/session");

        Assert.Equal("Reader", session.GetProperty("role").GetString());
        Assert.Contains(_app.Log, l => l.StartsWith("Warning", StringComparison.Ordinal) && l.Contains("too many groups", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Someone_without_groups_causes_no_warning_about_the_group_limit()
    {
        await _app.AsAsync(new Person("1", "rob"));

        Assert.DoesNotContain(_app.Log, l => l.Contains("too many groups", StringComparison.Ordinal));
    }

    [Fact]
    public async Task When_the_provider_is_unreachable_the_cmdb_runs_and_says_so_and_trying_again_works()
    {
        _app.Provider.IsDown = true;
        var browser = _app.Browser();

        using (var health = await browser.GetAsync(SignInApp.Path("/api/health")))
        {
            Assert.Equal(HttpStatusCode.OK, health.StatusCode);
        }

        Assert.Equal("/sign-in?error=unavailable&returnTo=%2Fzones", (await SignInApp.StartAsync(browser, "/zones")).OriginalString);

        _app.Provider.IsDown = false;
        _clock.Advance(TimeSpan.FromSeconds(6));
        using var response = await _app.SignInAsync(browser, new Person("1", "rob"), "/zones");
        Assert.Equal("/zones", response.Headers.Location!.OriginalString);
    }

    [Fact]
    public async Task A_provider_that_goes_down_later_is_noticed_before_the_browser_is_sent_there()
    {
        await _app.AsAsync(new Person("1", "rob"));
        _app.Provider.IsDown = true;
        _clock.Advance(TimeSpan.FromSeconds(6));

        Assert.Equal("/sign-in?error=unavailable", (await SignInApp.StartAsync(_app.Browser())).OriginalString);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Starting_many_sign_ins_does_not_flood_the_provider(bool isDown)
    {
        _app.Provider.IsDown = isDown;
        var browser = _app.Browser();
        await SignInApp.StartAsync(browser);
        var before = _app.Provider.Requests;

        for (var i = 0; i < 20; i++)
        {
            await SignInApp.StartAsync(browser);
        }

        Assert.Equal(before, _app.Provider.Requests);
    }

    [Fact]
    public async Task People_already_signed_in_carry_on_when_the_provider_goes_down()
    {
        var api = await _app.AsAsync(Cmdb.Domain.Identity.Role.Editor);
        _app.Provider.IsDown = true;

        await api.CreateTeamAsync();
    }

    [Fact]
    public async Task A_provider_that_goes_down_halfway_is_reported_as_unavailable()
    {
        var browser = _app.Browser();
        var callback = _app.Provider.SignIn(await SignInApp.StartAsync(browser, "/zones"), new Person("1", "rob"));
        _app.Provider.IsDown = true;

        using var response = await browser.GetAsync(callback);

        await AssertRefusedAsync(response, "unavailable");
        Assert.EndsWith("&returnTo=%2Fzones", response.Headers.Location!.OriginalString, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_cancelled_or_refused_sign_in_goes_back_to_the_sign_in_page()
    {
        var browser = _app.Browser();

        using var response = await browser.GetAsync(_app.Provider.Refuse(await SignInApp.StartAsync(browser, "/zones")));

        await AssertRefusedAsync(response, "refused");
        Assert.EndsWith("&returnTo=%2Fzones", response.Headers.Location!.OriginalString, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("iss", "https://evil.example")]
    [InlineData("aud", "another-app")]
    [InlineData("nonce", "from-another-sign-in")]
    [InlineData("exp", 1_700_000_000)]
    [InlineData("sub", "")]
    public async Task An_answer_with_a_wrong_claim_is_refused(string claim, object value)
    {
        _app.Provider.ChangeClaims = claims =>
        {
            claims[claim] = value;
            if (claim == "exp")
            {
                claims["nbf"] = claims["iat"] = 1_699_999_000;
            }
        };

        using var response = await _app.SignInAsync(_app.Browser(), new Person("1", "rob", null, SignInApp.AdministratorGroup));

        await AssertRefusedAsync(response, "failed");
    }

    [Fact]
    public async Task An_answer_signed_by_someone_else_is_refused()
    {
        _app.Provider.SignWithAnotherKey = true;

        using var response = await _app.SignInAsync(_app.Browser(), new Person("1", "rob", null, SignInApp.AdministratorGroup));

        await AssertRefusedAsync(response, "failed");
    }

    [Fact]
    public async Task An_answer_cannot_be_used_twice()
    {
        var browser = _app.Browser();
        var callback = _app.Provider.SignIn(await SignInApp.StartAsync(browser), new Person("1", "rob"));
        using var first = await browser.GetAsync(callback);
        Assert.True(SetsSession(first));

        using var second = await browser.GetAsync(callback);

        Assert.StartsWith("/sign-in?error=failed", second.Headers.Location!.OriginalString, StringComparison.Ordinal);
        Assert.False(SetsSession(second));
        Assert.Single((await _app.StoredAsync()).Audit);
    }

    [Fact]
    public async Task An_answer_meant_for_another_browser_is_refused()
    {
        var callback = _app.Provider.SignIn(await SignInApp.StartAsync(_app.Browser()), new Person("1", "attacker"));

        using var response = await _app.Browser().GetAsync(callback);

        await AssertRefusedAsync(response, "failed");
    }

    [Theory]
    [InlineData("?code=abc&state=forged")]
    [InlineData("?code=abc")]
    [InlineData("?error=x&error_description=forged")]
    [InlineData("")]
    public async Task A_made_up_answer_is_refused(string query)
    {
        using var response = await _app.Browser().GetAsync(SignInApp.Path("/api/session/sso/callback" + query));

        await AssertRefusedAsync(response, "failed");
    }

    [Theory]
    [InlineData("/signout-oidc")]
    [InlineData("/signout-callback-oidc")]
    public async Task Another_site_cannot_sign_someone_out_through_the_single_sign_on_addresses(string path)
    {
        var api = await _app.AsAsync(Cmdb.Domain.Identity.Role.Reader);

        await api.ExpectAsync(HttpStatusCode.NotFound, HttpMethod.Get, path);

        await api.GetAsync("/api/session");
    }

    [Fact]
    public async Task Signing_out_ends_the_cmdb_session_and_is_recorded_as_verified()
    {
        var api = await _app.AsAsync(Cmdb.Domain.Identity.Role.Reader);

        await api.ExpectAsync(HttpStatusCode.NoContent, HttpMethod.Delete, "/api/session");

        await api.ExpectAsync(HttpStatusCode.Unauthorized, HttpMethod.Get, "/api/session");
        Assert.Contains((await _app.StoredAsync()).Audit, e => e is { Action: AuditAction.SignedOut, IsVerified: true });
    }

    [Fact]
    public async Task Names_longer_than_our_limits_are_shortened()
    {
        var session = await (await _app.AsAsync(new Person("1", new string('u', 300), new string('n', 300)))).GetAsync("/api/session");

        Assert.Equal((100, 200), (session.GetProperty("username").GetString()!.Length, session.GetProperty("displayName").GetString()!.Length));
    }

    [Fact]
    public async Task The_client_secret_is_never_logged_and_tokens_are_not_at_the_levels_a_server_uses()
    {
        await _app.AsAsync(new Person("1", "rob"));
        _app.Provider.SignWithAnotherKey = true;
        using (await _app.SignInAsync(_app.Browser(), new Person("1", "rob")))
        {
        }

        _app.Provider.IsDown = true;
        _clock.Advance(TimeSpan.FromSeconds(6));
        await SignInApp.StartAsync(_app.Browser());

        Assert.NotEmpty(_app.Log);
        Assert.DoesNotContain(_app.Log, l => l.Contains(StandInProvider.ClientSecret, StringComparison.Ordinal));
        Assert.DoesNotContain(_app.Log.Where(l => !l.StartsWith("Trace", StringComparison.Ordinal) && !l.StartsWith("Debug", StringComparison.Ordinal)), l => l.Contains("eyJ", StringComparison.Ordinal));
    }
}
