using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Cmdb.Api.Tests;

/// <summary>
/// Small helpers for calling the API and creating the reference data a VM needs. Unless told otherwise, the
/// client signs in (as <see cref="Username"/>) before its first request, keeping the session cookie.
/// </summary>
internal sealed class ApiClient(HttpClient http, string? username = "test-user")
{
    private bool _signedIn = username is null;

    public string? Username => username;

    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    public HttpClient Http => http;

    public static string Unique(string prefix) => $"{prefix}-{Guid.NewGuid():N}"[..Math.Min(prefix.Length + 9, 63)];

    public async Task<HttpResponseMessage> SendAsync(HttpMethod method, string url, object? body = null)
    {
        if (!_signedIn)
        {
            _signedIn = true;
            using var signIn = await SendAsync(HttpMethod.Post, "/api/session", new { username });
            Assert.Equal(HttpStatusCode.OK, signIn.StatusCode);
        }

        using var request = new HttpRequestMessage(method, new Uri(url, UriKind.Relative));
        if (body is not null)
        {
            request.Content = JsonContent.Create(body, options: Json);
        }

        return await http.SendAsync(request);
    }

    public async Task<JsonElement> ExpectAsync(HttpStatusCode status, HttpMethod method, string url, object? body = null)
    {
        using var response = await SendAsync(method, url, body);
        var text = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == status, $"{method} {url}: expected {status}, got {response.StatusCode}: {text}");
        return string.IsNullOrEmpty(text) ? default : JsonDocument.Parse(text).RootElement.Clone();
    }

    public Task<JsonElement> PostAsync(string url, object body) => ExpectAsync(HttpStatusCode.Created, HttpMethod.Post, url, body);

    public Task<JsonElement> GetAsync(string url) => ExpectAsync(HttpStatusCode.OK, HttpMethod.Get, url);

    public Task<JsonElement> PutAsync(string url, object body) => ExpectAsync(HttpStatusCode.OK, HttpMethod.Put, url, body);

    public async Task<string> CreateZoneAsync(string? name = null) =>
        Id(await PostAsync("/api/zones", new { name = name ?? Unique("zone"), description = "Test zone" }));

    public async Task<string> CreateOsAsync(string? name = null, string family = "Linux", string major = "9", string? minor = "4") =>
        Id(await PostAsync("/api/catalog/operating-systems", new { family, vendor = "Red Hat", name = name ?? Unique("os"), edition = "Server", majorVersion = major, minorVersion = minor }));

    public async Task<string> CreateProductAsync(string? name = null, string type = "Database", string? vendor = "Vendor") =>
        Id(await PostAsync("/api/catalog/products", new { vendor, name = name ?? Unique("product"), type }));

    public async Task<string> CreateTeamAsync(string? name = null) =>
        Id(await PostAsync("/api/catalog/teams", new { name = name ?? Unique("team") }));

    public async Task<JsonElement> RegisterVmAsync(string name, string zoneId, string osId, string environment = "Production", string? ownerId = null) =>
        await PostAsync("/api/virtual-machines", new { name, zoneId, environment, operatingSystemId = osId, operatingSystemBuild = "5.14.0-427.el9", ownerId, description = "Test VM" });

    public static string Id(JsonElement element) => element.GetProperty("id").GetString()!;
}
