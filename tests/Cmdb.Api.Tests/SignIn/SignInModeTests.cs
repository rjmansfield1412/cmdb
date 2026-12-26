using System.Net;
using System.Security.Claims;
using Cmdb.Domain.Identity;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

namespace Cmdb.Api.Tests.SignIn;

public sealed class SignInModeTests : IDisposable
{
    private readonly CmdbApiFactory _server = new();

    public void Dispose() => _server.Dispose();

    private static async Task<string> SessionCookieAsync(SignInApp app, string mode)
    {
        var browser = app.Browser();
        using var response = mode == "SingleSignOn"
            ? await app.SignInAsync(browser, new Person("1", "rob", null, SignInApp.AdministratorGroup))
            : await new ApiClient(browser, null).SendAsync(HttpMethod.Post, "/api/session", new { username = "rob" });
        return response.Headers.GetValues("Set-Cookie").Single(c => c.StartsWith("cmdb.session=", StringComparison.Ordinal)).Split(';')[0];
    }

    private static async Task<HttpStatusCode> StatusAsync(HttpClient http, string path = "/api/session")
    {
        using var response = await http.GetAsync(SignInApp.Path(path));
        return response.StatusCode;
    }

    [Theory]
    [InlineData("SingleSignOn")]
    [InlineData("ReadOnlyFallback")]
    [InlineData("UsernameOnly")]
    public async Task Anyone_can_ask_how_to_sign_in(string mode)
    {
        using var app = new SignInApp(_server, mode);

        var options = await new ApiClient(app.Browser(), null).GetAsync("/api/session/options");

        Assert.Equal($$"""{"mode":"{{mode}}"}""", options.ToString());
    }

    [Fact]
    public async Task In_single_sign_on_mode_a_username_is_not_enough_even_through_the_api()
    {
        using var app = new SignInApp(_server, "SingleSignOn");
        var api = new ApiClient(app.Browser(), null);

        await api.ExpectAsync(HttpStatusCode.NotFound, HttpMethod.Post, "/api/session", new { username = "rob" });

        await api.ExpectAsync(HttpStatusCode.Unauthorized, HttpMethod.Get, "/api/session");
        Assert.Empty((await app.StoredAsync()).Users);
    }

    [Theory]
    [InlineData("ReadOnlyFallback", "Reader")]
    [InlineData("UsernameOnly", "Administrator")]
    public async Task With_only_a_username_the_mode_decides_the_role(string mode, string role)
    {
        using var app = new SignInApp(_server, mode);
        var api = new ApiClient(app.Browser(), "rob");

        var session = await api.GetAsync("/api/session");

        Assert.Equal((role, false), (session.GetProperty("role").GetString(), session.GetProperty("isVerified").GetBoolean()));
        await api.ExpectAsync(role == "Reader" ? HttpStatusCode.Forbidden : HttpStatusCode.Created, HttpMethod.Post, "/api/zones", new { name = "UK" });
        Assert.All((await app.StoredAsync()).Audit, e => Assert.False(e.IsVerified));
    }

    [Theory]
    [InlineData("ReadOnlyFallback")]
    [InlineData("UsernameOnly")]
    public async Task Without_single_sign_on_its_addresses_do_nothing(string mode)
    {
        using var app = new SignInApp(_server, mode);

        Assert.Equal(HttpStatusCode.NotFound, await StatusAsync(app.Browser(), "/api/session/sso"));
        // Nothing listens at the callback, and an unknown address needs a sign-in like any other.
        Assert.Equal(HttpStatusCode.Unauthorized, await StatusAsync(app.Browser(), "/api/session/sso/callback?code=x&state=y"));
    }

    [Theory]
    [InlineData("SingleSignOn")]
    [InlineData("ReadOnlyFallback")]
    [InlineData("UsernameOnly")]
    public async Task A_cookie_survives_a_restart_in_the_same_mode_but_not_in_another(string issuedIn)
    {
        string cookie;
        using (var app = new SignInApp(_server, issuedIn))
        {
            cookie = await SessionCookieAsync(app, issuedIn);
        }

        foreach (var mode in new[] { "SingleSignOn", "ReadOnlyFallback", "UsernameOnly" })
        {
            using var restarted = new SignInApp(_server, mode);
            Assert.Equal((mode, mode == issuedIn ? HttpStatusCode.OK : HttpStatusCode.Unauthorized), (mode, await StatusAsync(restarted.WithCookie(cookie))));
        }
    }

    [Theory]
    [InlineData(true, true, true)]
    [InlineData(false, true, true)]
    [InlineData(true, false, true)]
    [InlineData(true, true, false)]
    public async Task A_cookie_without_a_mode_role_or_verification_is_refused(bool withMode, bool withRole, bool withVerified)
    {
        using var app = new SignInApp(_server, "UsernameOnly");
        var id = ApiClient.Id(await new ApiClient(app.Browser(), "rob").GetAsync("/api/session"));
        var claims = new List<Claim> { new(ClaimTypes.NameIdentifier, id) };
        claims.AddRange(withMode ? [new Claim("cmdb.mode", "UsernameOnly")] : []);
        claims.AddRange(withRole ? [new Claim("cmdb.role", "Administrator")] : []);
        claims.AddRange(withVerified ? [new Claim("cmdb.verified", "False")] : []);
        const string scheme = CookieAuthenticationDefaults.AuthenticationScheme;
        var ticket = new AuthenticationTicket(new ClaimsPrincipal(new ClaimsIdentity(claims, scheme)), new AuthenticationProperties { ExpiresUtc = DateTimeOffset.UtcNow.AddHours(1) }, scheme);
        var cookie = "cmdb.session=" + app.Services.GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>().Get(scheme).TicketDataFormat.Protect(ticket);

        Assert.Equal(withMode && withRole && withVerified ? HttpStatusCode.OK : HttpStatusCode.Unauthorized, await StatusAsync(app.WithCookie(cookie)));
    }

    [Theory]
    [InlineData("SingleSignOn", null, 240)]
    [InlineData("UsernameOnly", null, 240)]
    [InlineData("UsernameOnly", "00:15:00", 15)]
    [InlineData("SingleSignOn", "24:00:00", 1440)]
    public async Task A_sign_in_ends_after_the_configured_time_even_when_used_all_along(string mode, string? duration, int minutes)
    {
        var clock = new FakeTimeProvider(DateTimeOffset.UtcNow);
        using var app = duration is null ? new SignInApp(_server, mode, clock) : new SignInApp(_server, mode, clock, ("SignIn:Duration", duration));
        var browser = app.Browser();
        if (mode == "SingleSignOn")
        {
            using var response = await app.SignInAsync(browser, new Person("1", "rob"));
        }
        else
        {
            using var response = await new ApiClient(browser, null).SendAsync(HttpMethod.Post, "/api/session", new { username = "rob" });
        }

        for (var step = 0; step < 4; step++)
        {
            clock.Advance(TimeSpan.FromMinutes(minutes / 4.0) - TimeSpan.FromSeconds(5));
            Assert.Equal(HttpStatusCode.OK, await StatusAsync(browser));
        }

        clock.Advance(TimeSpan.FromSeconds(25));
        Assert.Equal(HttpStatusCode.Unauthorized, await StatusAsync(browser));
    }

    [Fact]
    public void Outside_development_the_mode_must_be_chosen()
    {
        using var app = new SignInApp(_server, mode: null);

        var error = Assert.Throws<InvalidOperationException>(app.Browser);

        Assert.Contains("SignIn:Mode", error.Message, StringComparison.Ordinal);
        Assert.False(File.Exists(_server.DatabasePath));
    }

    [Theory]
    [InlineData("SignIn:Mode", "")]
    [InlineData("SignIn:Mode", "Both")]
    [InlineData("SignIn:Mode", "3")]
    [InlineData("SignIn:Duration", "4 hours")]
    [InlineData("SignIn:Duration", "4")]
    [InlineData("SignIn:Duration", "00:14:59")]
    [InlineData("SignIn:Duration", "1.00:00:01")]
    [InlineData("SignIn:SingleSignOn:Authority", "")]
    [InlineData("SignIn:SingleSignOn:Authority", "login.example.test")]
    [InlineData("SignIn:SingleSignOn:Authority", "http://login.example.test")]
    [InlineData("SignIn:SingleSignOn:ClientId", " ")]
    [InlineData("SignIn:SingleSignOn:ClientSecret", "")]
    [InlineData("SignIn:SingleSignOn:RoleClaim", " ")]
    [InlineData("SignIn:SingleSignOn:Editors", "cmdb-editors", "SignIn:SingleSignOn:Editors:0", "")]
    [InlineData("SignIn:SingleSignOn:Editors:0", "")]
    [InlineData("SignIn:SingleSignOn:Administrators:0", " ")]
    public void A_missing_or_invalid_setting_stops_startup_and_is_named(string key, string value, string? otherKey = null, string? otherValue = null)
    {
        (string, string)[] settings = otherKey is null ? [(key, value)] : [(key, value), (otherKey, otherValue!)];
        using var app = new SignInApp(_server, "SingleSignOn", null, settings);

        var error = Assert.Throws<InvalidOperationException>(app.Browser);

        Assert.Contains(key.Replace(":0", "", StringComparison.Ordinal), error.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(StandInProvider.ClientSecret, error.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Spaces_around_a_group_in_the_settings_are_ignored()
    {
        using var app = new SignInApp(_server, "SingleSignOn", null, ("SignIn:SingleSignOn:Editors:0", " ops "));

        var session = await (await app.AsAsync(new Person("1", "rob", null, "ops"))).GetAsync("/api/session");

        Assert.Equal("Editor", session.GetProperty("role").GetString());
    }

    [Fact]
    public async Task Audit_entries_and_people_say_whether_they_were_verified()
    {
        using (var usernameOnly = new SignInApp(_server, "UsernameOnly"))
        {
            await new ApiClient(usernameOnly.Browser(), "rob").CreateTeamAsync("Before");
        }

        using var app = new SignInApp(_server, "SingleSignOn");
        var api = await app.AsAsync(Role.Administrator);
        await api.CreateTeamAsync("After");

        var entries = (await api.GetAsync("/api/audit?itemType=Team")).GetProperty("items").EnumerateArray()
            .Select(e => (e.GetProperty("itemName").GetString(), e.GetProperty("isVerified").GetBoolean()));
        Assert.Equal([("After", true), ("Before", false)], entries);
    }
}
