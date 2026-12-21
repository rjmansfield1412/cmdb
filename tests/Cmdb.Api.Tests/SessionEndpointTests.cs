using System.Net;
using Cmdb.Domain.Audit;
using Cmdb.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Cmdb.Api.Tests;

public class SessionEndpointTests(CmdbApiFactory factory) : IClassFixture<CmdbApiFactory>
{
    private ApiClient Anonymous => new(factory.CreateClient(), username: null);

    private async Task<List<AuditEntry>> AuditForAsync(Guid userId)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<CmdbDbContext>();
        return await db.AuditLog.Where(e => e.ItemId == userId).ToListAsync();
    }

    [Fact]
    public async Task Sign_in_returns_the_user_and_sets_a_strict_http_only_cookie()
    {
        var api = Anonymous;
        var name = ApiClient.Unique("rob");

        using var response = await api.SendAsync(HttpMethod.Post, "/api/session", new { username = name });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var cookie = Assert.Single(response.Headers.GetValues("Set-Cookie"));
        Assert.Contains("httponly", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=strict", cookie, StringComparison.OrdinalIgnoreCase);
        var session = await api.GetAsync("/api/session");
        Assert.Equal((name, name), (session.GetProperty("username").GetString(), session.GetProperty("displayName").GetString()));
    }

    [Fact]
    public async Task Signing_in_again_in_another_case_is_the_same_user_and_each_sign_in_is_recorded()
    {
        var name = ApiClient.Unique("ann");
        var first = await Anonymous.ExpectAsync(HttpStatusCode.OK, HttpMethod.Post, "/api/session", new { username = name });
        var second = await Anonymous.ExpectAsync(HttpStatusCode.OK, HttpMethod.Post, "/api/session", new { username = name.ToUpperInvariant() });

        var id = ApiClient.Id(first);
        Assert.Equal(id, ApiClient.Id(second));
        var entries = await AuditForAsync(Guid.Parse(id));
        Assert.Equal(2, entries.Count(e => e.Action == AuditAction.SignedIn));
    }

    [Fact]
    public async Task A_password_in_the_sign_in_request_is_rejected()
    {
        var problem = await Anonymous.ExpectAsync(HttpStatusCode.BadRequest, HttpMethod.Post, "/api/session", new { username = "rob", password = "secret-value" });

        Assert.DoesNotContain("secret-value", problem.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_blank_username_is_rejected() =>
        await Anonymous.ExpectAsync(HttpStatusCode.BadRequest, HttpMethod.Post, "/api/session", new { username = " " });

    [Theory]
    [InlineData("GET", "/api/session")]
    [InlineData("GET", "/api/zones")]
    [InlineData("POST", "/api/zones")]
    [InlineData("GET", "/api/catalog/products")]
    [InlineData("GET", "/api/virtual-machines")]
    [InlineData("DELETE", "/api/virtual-machines/00000000-0000-0000-0000-000000000001")]
    [InlineData("GET", "/api/audit")]
    public async Task Without_signing_in_the_api_answers_401(string method, string url)
    {
        using var response = await Anonymous.SendAsync(new HttpMethod(method), url, method == "POST" ? new { name = "x" } : null);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Health_needs_no_sign_in() =>
        await Anonymous.ExpectAsync(HttpStatusCode.OK, HttpMethod.Get, "/api/health");

    [Fact]
    public async Task Sign_out_is_recorded_and_ends_the_session()
    {
        var api = new ApiClient(factory.CreateClient(), ApiClient.Unique("leaver"));
        var user = await api.GetAsync("/api/session");

        await api.ExpectAsync(HttpStatusCode.NoContent, HttpMethod.Delete, "/api/session");

        await api.ExpectAsync(HttpStatusCode.Unauthorized, HttpMethod.Get, "/api/zones");
        Assert.Contains(await AuditForAsync(Guid.Parse(ApiClient.Id(user))), e => e.Action == AuditAction.SignedOut);
    }

    [Fact]
    public async Task A_cookie_for_a_user_who_no_longer_exists_is_signed_out()
    {
        var api = new ApiClient(factory.CreateClient(), ApiClient.Unique("ghost"));
        var id = Guid.Parse(ApiClient.Id(await api.GetAsync("/api/session")));
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<CmdbDbContext>();
            await db.AuditLog.Where(e => e.UserId == new Cmdb.Domain.Identity.UserId(id)).ExecuteDeleteAsync();
            await db.Users.Where(u => u.Id == new Cmdb.Domain.Identity.UserId(id)).ExecuteDeleteAsync();
        }

        await api.ExpectAsync(HttpStatusCode.Unauthorized, HttpMethod.Post, "/api/zones", new { name = ApiClient.Unique("zone") });
    }
}
