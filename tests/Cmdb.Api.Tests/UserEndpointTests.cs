using System.Net;

namespace Cmdb.Api.Tests;

public class UserEndpointTests(CmdbApiFactory factory) : IClassFixture<CmdbApiFactory>
{
    [Fact]
    public async Task Users_are_listed_by_display_name_ignoring_case()
    {
        var suffix = ApiClient.Unique("");
        var zed = new ApiClient(factory.CreateClient(), "Zed" + suffix);
        var ann = new ApiClient(factory.CreateClient(), "ann" + suffix);
        var bob = new ApiClient(factory.CreateClient(), "Bob" + suffix);
        await zed.GetAsync("/api/session");
        await ann.GetAsync("/api/session");
        await bob.GetAsync("/api/session");

        var users = (await ann.GetAsync("/api/users")).EnumerateArray().ToList();

        var ours = users.Select(u => u.GetProperty("displayName").GetString()!).Where(n => n.EndsWith(suffix, StringComparison.Ordinal)).ToList();
        Assert.Equal(["ann" + suffix, "Bob" + suffix, "Zed" + suffix], ours);
        Assert.All(users, u => Assert.True(u.TryGetProperty("username", out _) && u.TryGetProperty("id", out _)));
    }

    [Fact]
    public async Task Listing_users_needs_a_signed_in_user() =>
        await new ApiClient(factory.CreateClient(), username: null).ExpectAsync(HttpStatusCode.Unauthorized, HttpMethod.Get, "/api/users");
}
