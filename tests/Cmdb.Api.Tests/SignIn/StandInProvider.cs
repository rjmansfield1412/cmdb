using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Cmdb.Api.Tests.SignIn;

/// <summary>Someone in the stand-in provider's directory.</summary>
internal sealed record Person(string Subject, string Username, string? Name = null, params string[] Groups);

/// <summary>
/// An OpenID Connect provider for tests, reached through the CMDB's own back channel. It issues real signed tokens and
/// checks what a real one checks (client secret, redirect address, PKCE, one use per code), so the whole sign-in runs
/// without an outside service. Tests can make it answer wrongly.
/// </summary>
internal sealed class StandInProvider : HttpMessageHandler
{
    public const string Issuer = "https://login.example.test";
    public const string ClientId = "cmdb";
    public const string ClientSecret = "s3cret-that-must-never-be-logged";

    private sealed record Grant(Person Person, string Nonce, string Challenge, string RedirectUri);

    private readonly Dictionary<string, Grant> _grants = [];
    private readonly RsaSecurityKey _key = new(RSA.Create(2048)) { KeyId = "key-1" };

    public bool IsDown { get; set; }

    /// <summary>How many requests the CMDB itself has sent, answered or not.</summary>
    public int Requests { get; private set; }

    /// <summary>Signs with a key the provider never published, under the published key's name.</summary>
    public bool SignWithAnotherKey { get; set; }

    /// <summary>Changes the claims of the next tokens, to make them wrong.</summary>
    public Action<Dictionary<string, object>> ChangeClaims { get; set; } = _ => { };

    /// <summary>The query of the last request that sent someone's browser to the provider.</summary>
    public Dictionary<string, string> LastRequest { get; private set; } = [];

    /// <summary>What the provider's sign-in page does: the person signs in and is sent back to the CMDB with a code.</summary>
    public Uri SignIn(Uri request, Person person)
    {
        LastRequest = Query(request);
        Assert.Equal((Issuer, "/authorize"), (request.GetLeftPart(UriPartial.Authority), request.AbsolutePath));
        Assert.Equal((ClientId, "code", "S256"), (LastRequest["client_id"], LastRequest["response_type"], LastRequest["code_challenge_method"]));
        var code = Guid.NewGuid().ToString("N");
        _grants[code] = new Grant(person, LastRequest["nonce"], LastRequest["code_challenge"], LastRequest["redirect_uri"]);
        return Answer(("code", code));
    }

    /// <summary>What happens when the person presses Cancel, or the provider won't let them use the CMDB.</summary>
    public Uri Refuse(Uri request)
    {
        LastRequest = Query(request);
        return Answer(("error", "access_denied"));
    }

    private Uri Answer((string Key, string Value) result) =>
        new(QueryHelpers.AddQueryString(LastRequest["redirect_uri"], new Dictionary<string, string?> { [result.Key] = result.Value, ["state"] = LastRequest["state"] }));

    private static Dictionary<string, string> Query(Uri uri) => QueryHelpers.ParseQuery(uri.Query).ToDictionary(p => p.Key, p => p.Value.ToString());

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Requests++;
        if (IsDown)
        {
            throw new HttpRequestException("The provider is down.");
        }

        return request.RequestUri!.AbsolutePath switch
        {
            "/.well-known/openid-configuration" => Json(new
            {
                issuer = Issuer,
                authorization_endpoint = Issuer + "/authorize",
                token_endpoint = Issuer + "/token",
                jwks_uri = Issuer + "/keys",
                end_session_endpoint = Issuer + "/logout",
            }),
            "/keys" => Json(new { keys = new[] { PublicKey() } }),
            "/token" => Redeem(Query(new Uri(Issuer + "/?" + await request.Content!.ReadAsStringAsync(cancellationToken)))),
            _ => new HttpResponseMessage(HttpStatusCode.NotFound),
        };
    }

    private HttpResponseMessage Redeem(Dictionary<string, string> form)
    {
        var challenge = Base64UrlEncoder.Encode(SHA256.HashData(Encoding.ASCII.GetBytes(form.GetValueOrDefault("code_verifier", ""))));
        if (!_grants.Remove(form["code"], out var grant) || grant.Challenge != challenge || grant.RedirectUri != form["redirect_uri"]
            || form["client_id"] != ClientId || form["client_secret"] != ClientSecret)
        {
            return Json(new { error = "invalid_grant" }, HttpStatusCode.BadRequest);
        }

        return Json(new { access_token = "access", token_type = "Bearer", id_token = IdToken(grant) });
    }

    private string IdToken(Grant grant)
    {
        var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var claims = new Dictionary<string, object>
        {
            ["iss"] = Issuer,
            ["aud"] = ClientId,
            ["sub"] = grant.Person.Subject,
            ["nonce"] = grant.Nonce,
            ["iat"] = now,
            ["nbf"] = now,
            ["exp"] = now + 300,
            ["preferred_username"] = grant.Person.Username,
        };
        if (grant.Person.Name is { } name)
        {
            claims["name"] = name;
        }

        if (grant.Person.Groups.Length > 0)
        {
            claims["groups"] = grant.Person.Groups;
        }

        ChangeClaims(claims);
        var key = SignWithAnotherKey ? new RsaSecurityKey(RSA.Create(2048)) { KeyId = _key.KeyId } : _key;
        return new JsonWebTokenHandler { SetDefaultTimesOnTokenCreation = false }.CreateToken(JsonSerializer.Serialize(claims), new SigningCredentials(key, SecurityAlgorithms.RsaSha256));
    }

    private object PublicKey()
    {
        var rsa = _key.Rsa.ExportParameters(includePrivateParameters: false);
        return new { kty = "RSA", use = "sig", alg = "RS256", kid = _key.KeyId, n = Base64UrlEncoder.Encode(rsa.Modulus), e = Base64UrlEncoder.Encode(rsa.Exponent) };
    }

    private static HttpResponseMessage Json(object body, HttpStatusCode status = HttpStatusCode.OK) => new(status) { Content = JsonContent.Create(body) };
}
