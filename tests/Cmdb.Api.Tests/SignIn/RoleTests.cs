using System.Net;
using System.Text.RegularExpressions;
using Cmdb.Api.Identity;
using Cmdb.Domain.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace Cmdb.Api.Tests.SignIn;

/// <summary>What each role may do, tried through the API for every endpoint that changes something.</summary>
public sealed partial class RoleTests : IClassFixture<RoleTests.Fixture>
{
    /// <summary>One app and one signed-in person per role, for all the tests.</summary>
    public sealed class Fixture : IDisposable
    {
        private readonly CmdbApiFactory _server = new();
        private readonly Dictionary<Role, ApiClient> _people = [];

        public Fixture() => App = new SignInApp(_server, "SingleSignOn");

        internal SignInApp App { get; }

        internal async Task<ApiClient> AsAsync(Role role) => _people.TryGetValue(role, out var api) ? api : _people[role] = await App.AsAsync(role);

        public void Dispose()
        {
            App.Dispose();
            _server.Dispose();
        }
    }

    private const string Vm = "api/virtual-machines";
    private const string App = "api/applications";
    private const string Component = App + "/{id:guid}/components";

    /// <summary>The plan's table, one line per endpoint. A new changing endpoint must be added here with its role.</summary>
    private static readonly Dictionary<string, Role> ChangingEndpoints = new()
    {
        ["DELETE api/session"] = Role.Reader,

        [$"POST {Vm}"] = Role.Editor,
        [$"PUT {Vm}/{{id:guid}}/name"] = Role.Editor,
        [$"PUT {Vm}/{{id:guid}}/environment"] = Role.Editor,
        [$"PUT {Vm}/{{id:guid}}/operating-system"] = Role.Editor,
        [$"PUT {Vm}/{{id:guid}}/details"] = Role.Editor,
        [$"DELETE {Vm}/{{id:guid}}"] = Role.Editor,
        [$"POST {Vm}/{{id:guid}}/software"] = Role.Editor,
        [$"PUT {Vm}/{{id:guid}}/software/{{softwareId:guid}}"] = Role.Editor,
        [$"DELETE {Vm}/{{id:guid}}/software/{{softwareId:guid}}"] = Role.Editor,

        [$"POST {App}"] = Role.Editor,
        [$"PUT {App}/{{id:guid}}/name"] = Role.Editor,
        [$"PUT {App}/{{id:guid}}/details"] = Role.Editor,
        [$"DELETE {App}/{{id:guid}}"] = Role.Editor,
        [$"POST {App}/{{id:guid}}/dependencies"] = Role.Editor,
        [$"DELETE {App}/{{id:guid}}/dependencies/{{dependsOnId:guid}}"] = Role.Editor,
        [$"POST {App}/{{id:guid}}/review"] = Role.Editor,
        [$"POST {App}/{{id:guid}}/copies"] = Role.Editor,
        [$"POST {Component}"] = Role.Editor,
        [$"PUT {Component}/{{componentId:guid}}"] = Role.Editor,
        [$"DELETE {Component}/{{componentId:guid}}"] = Role.Editor,
        [$"POST {Component}/{{componentId:guid}}/placements"] = Role.Editor,
        [$"PUT {Component}/{{componentId:guid}}/placements/{{placementId:guid}}"] = Role.Editor,
        [$"DELETE {Component}/{{componentId:guid}}/placements/{{placementId:guid}}"] = Role.Editor,
        [$"POST {Component}/{{componentId:guid}}/endpoints"] = Role.Editor,
        [$"PUT {Component}/{{componentId:guid}}/endpoints/{{endpointId:guid}}"] = Role.Editor,
        [$"DELETE {Component}/{{componentId:guid}}/endpoints/{{endpointId:guid}}"] = Role.Editor,

        ["POST api/catalog/products"] = Role.Editor,
        ["PUT api/catalog/products/{id:guid}"] = Role.Administrator,
        ["DELETE api/catalog/products/{id:guid}"] = Role.Administrator,
        ["POST api/catalog/teams"] = Role.Editor,
        ["PUT api/catalog/teams/{id:guid}"] = Role.Administrator,
        ["DELETE api/catalog/teams/{id:guid}"] = Role.Administrator,
        ["POST api/catalog/operating-systems"] = Role.Administrator,
        ["PUT api/catalog/operating-systems/{id:guid}"] = Role.Administrator,
        ["DELETE api/catalog/operating-systems/{id:guid}"] = Role.Administrator,
        ["POST api/zones"] = Role.Administrator,
        ["PUT api/zones/{id:guid}"] = Role.Administrator,
        ["PUT api/zones/{id:guid}/external-domain"] = Role.Administrator,
        ["DELETE api/zones/{id:guid}"] = Role.Administrator,
    };

    private readonly Fixture _fixture;
    private readonly List<(string Name, RouteEndpoint Endpoint)> _endpoints;

    public RoleTests(Fixture fixture)
    {
        ArgumentNullException.ThrowIfNull(fixture);
        _fixture = fixture;

        // An endpoint that names no method answers all of them, so it counts as changing something.
        _endpoints = fixture.App.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>()
            .SelectMany(e => (e.Metadata.GetMetadata<IHttpMethodMetadata>()?.HttpMethods ?? ["ANY"]).Select(m => ($"{m} {e.RoutePattern.RawText?.TrimStart('/')}", e)))
            .ToList();
    }

    public static TheoryData<string, Role> ChangingEndpointsByRole()
    {
        var data = new TheoryData<string, Role>();
        foreach (var endpoint in ChangingEndpoints.Keys.Where(e => e != "DELETE api/session"))
        {
            foreach (var role in Enum.GetValues<Role>())
            {
                data.Add(endpoint, role);
            }
        }

        return data;
    }

    private static bool IsAnonymous(RouteEndpoint endpoint) => endpoint.Metadata.GetMetadata<IAllowAnonymous>() is not null;

    [Fact]
    public void Every_endpoint_that_changes_something_requires_the_role_in_the_plan()
    {
        var changing = _endpoints.Where(e => !e.Name.StartsWith("GET ", StringComparison.Ordinal) && !IsAnonymous(e.Endpoint)).ToList();

        Assert.All(changing, e => Assert.True(e.Endpoint.Metadata.GetMetadata<RequireRoleAttribute>() is not null, $"{e.Name} changes something but requires no role. Add [RequireRole]."));
        Assert.Equal(
            ChangingEndpoints.Select(e => $"{e.Key}: {e.Value}").Order(StringComparer.Ordinal),
            changing.Select(e => $"{e.Name}: {e.Endpoint.Metadata.GetOrderedMetadata<RequireRoleAttribute>().Max(r => r.Role)}").Order(StringComparer.Ordinal));
    }

    [Fact]
    public void Only_these_endpoints_answer_without_a_sign_in() =>
        Assert.Equal(
            ["GET api/health", "GET api/session/options", "GET api/session/sso", "POST api/session"],
            _endpoints.Where(e => IsAnonymous(e.Endpoint)).Select(e => e.Name).Order(StringComparer.Ordinal));

    [Theory]
    [MemberData(nameof(ChangingEndpointsByRole))]
    public async Task Each_role_can_change_what_the_plan_says_and_no_more(string endpoint, Role role)
    {
        ArgumentNullException.ThrowIfNull(endpoint);
        var (method, route) = (endpoint.Split(' ')[0], endpoint.Split(' ')[1]);
        var needed = ChangingEndpoints[endpoint];
        var api = await _fixture.AsAsync(role);

        // The ids don't exist and the body is empty, so someone allowed in gets a 400 or 404 instead.
        using var response = await api.SendAsync(new HttpMethod(method), "/" + RouteValue().Replace(route, _ => Guid.NewGuid().ToString()), method == "DELETE" ? null : new { });
        var text = await response.Content.ReadAsStringAsync();

        if (role >= needed)
        {
            Assert.True(response.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.NotFound, $"{role} should be let in, but got {response.StatusCode}: {text}");
        }
        else
        {
            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
            Assert.Contains($"You need the {needed} role", text, StringComparison.Ordinal);
        }
    }

    [Theory]
    [InlineData("/api/virtual-machines")]
    [InlineData("/api/applications")]
    [InlineData("/api/zones")]
    [InlineData("/api/catalog/operating-systems")]
    [InlineData("/api/catalog/products")]
    [InlineData("/api/catalog/teams")]
    [InlineData("/api/users")]
    [InlineData("/api/audit")]
    public async Task A_reader_can_see_everything(string url) =>
        await (await _fixture.AsAsync(Role.Reader)).GetAsync(url);

    [Fact]
    public async Task An_editor_can_do_the_everyday_work()
    {
        var admin = await _fixture.AsAsync(Role.Administrator);
        var (zone, os) = (await admin.CreateZoneAsync(), await admin.CreateOsAsync());
        var editor = await _fixture.AsAsync(Role.Editor);

        var vm = ApiClient.Id(await editor.RegisterVmAsync(ApiClient.Unique("vm"), zone, os, ownerId: await editor.CreateTeamAsync()));
        await editor.PostAsync($"/api/virtual-machines/{vm}/software", new { productId = await editor.CreateProductAsync(), version = "1" });
        await editor.ExpectAsync(HttpStatusCode.NoContent, HttpMethod.Delete, $"/api/virtual-machines/{vm}");
    }

    [Theory]
    [InlineData(Role.Reader, false)]
    [InlineData(Role.Editor, false)]
    [InlineData(Role.Administrator, true)]
    public async Task Only_administrators_see_sign_ins(Role role, bool sees)
    {
        var api = await _fixture.AsAsync(role);
        var me = ApiClient.Id(await api.GetAsync("/api/session"));

        foreach (var query in new[] { "?itemType=User", "?action=SignedIn", "?action=SignedIn&action=SignedOut&action=Created&itemType=User", $"?user={me}&itemType=User" })
        {
            var page = await api.GetAsync("/api/audit" + query);
            Assert.Equal((query, sees, sees), (query, page.GetProperty("totalCount").GetInt32() > 0, page.GetProperty("items").GetArrayLength() > 0));
        }
    }

    [GeneratedRegex(@"\{[^}]+\}")]
    private static partial Regex RouteValue();
}
