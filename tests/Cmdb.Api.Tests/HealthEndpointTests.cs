using System.Net;

namespace Cmdb.Api.Tests;

public class HealthEndpointTests(CmdbApiFactory factory) : IClassFixture<CmdbApiFactory>
{
    [Fact]
    public async Task Health_returns_ok()
    {
        using var client = factory.CreateClient();

        var response = await client.GetAsync(new Uri("/api/health", UriKind.Relative));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}
