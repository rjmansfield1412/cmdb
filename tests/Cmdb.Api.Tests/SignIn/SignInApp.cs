using System.Collections.Concurrent;
using System.Net;
using Cmdb.Domain.Audit;
using Cmdb.Domain.Identity;
using Cmdb.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Cmdb.Api.Tests.SignIn;

/// <summary>
/// The API as it runs outside development, in a chosen sign-in mode. Apps made from the same <see cref="CmdbApiFactory"/>
/// share its database and cookie keys, like one server restarted with other settings.
/// </summary>
internal sealed class SignInApp(CmdbApiFactory server, string? mode, TimeProvider? clock = null, params (string Key, string Value)[] settings) : IDisposable
{
    public const string EditorGroup = "cmdb-editors";
    public const string AdministratorGroup = "cmdb-admins";

    private WebApplicationFactory<Program>? _app;

    public StandInProvider Provider { get; } = new();

    public ConcurrentQueue<string> Log { get; } = new();

    public IServiceProvider Services => App.Services;

    private WebApplicationFactory<Program> App => _app ??= server.WithWebHostBuilder(builder =>
    {
        builder.UseEnvironment("Production");
        if (mode is not null)
        {
            builder.UseSetting("SignIn:Mode", mode);
        }

        builder.UseSetting("SignIn:SingleSignOn:Authority", StandInProvider.Issuer);
        builder.UseSetting("SignIn:SingleSignOn:ClientId", StandInProvider.ClientId);
        builder.UseSetting("SignIn:SingleSignOn:ClientSecret", StandInProvider.ClientSecret);
        builder.UseSetting("SignIn:SingleSignOn:Editors:0", EditorGroup);
        builder.UseSetting("SignIn:SingleSignOn:Administrators:0", AdministratorGroup);
        builder.UseSetting("Logging:LogLevel:Default", "Trace");
        builder.UseSetting("Logging:LogLevel:Microsoft.AspNetCore", "Trace");

        foreach (var (key, value) in settings)
        {
            builder.UseSetting(key, value);
        }

        builder.ConfigureLogging(logging => logging.AddProvider(new QueueLogger(Log)));
        builder.ConfigureTestServices(services =>
        {
            services.Configure<OpenIdConnectOptions>(OpenIdConnectDefaults.AuthenticationScheme, options => options.BackchannelHttpHandler = Provider);
            services.AddDataProtection().SetApplicationName("cmdb-tests").PersistKeysToFileSystem(Directory.CreateDirectory(System.IO.Path.Combine(server.DatabaseDirectory, "keys")));
            if (clock is not null)
            {
                services.AddSingleton(clock);
            }
        });
    });

    /// <summary>A browser: keeps cookies, and leaves redirects to the test.</summary>
    public HttpClient Browser() => App.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, BaseAddress = new Uri("https://localhost") });

    /// <summary>A browser that sends exactly this cookie.</summary>
    public HttpClient WithCookie(string cookie)
    {
        var http = App.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, HandleCookies = false, BaseAddress = new Uri("https://localhost") });
        http.DefaultRequestHeaders.Add("Cookie", cookie);
        return http;
    }

    public static Uri Path(string path) => new(path, UriKind.Relative);

    /// <summary>Starts single sign-on and returns where the browser is sent.</summary>
    public static async Task<Uri> StartAsync(HttpClient browser, string? returnTo = null)
    {
        using var response = await browser.GetAsync(Path("/api/session/sso" + (returnTo is null ? "" : $"?returnTo={Uri.EscapeDataString(returnTo)}")));
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        return response.Headers.Location!;
    }

    /// <summary>The whole single sign-on, up to the CMDB's answer to the browser coming back.</summary>
    public async Task<HttpResponseMessage> SignInAsync(HttpClient browser, Person person, string? returnTo = null) =>
        await browser.GetAsync(Provider.SignIn(await StartAsync(browser, returnTo), person));

    /// <summary>An API client signed in through the provider.</summary>
    public async Task<ApiClient> AsAsync(Person person)
    {
        var browser = Browser();
        using var response = await SignInAsync(browser, person);
        Assert.Equal("/", response.Headers.Location?.OriginalString);
        return new ApiClient(browser, username: null);
    }

    public Task<ApiClient> AsAsync(Role role) =>
        AsAsync(new Person(ApiClient.Unique("person"), ApiClient.Unique("name"), null, role switch
        {
            Role.Administrator => [AdministratorGroup],
            Role.Editor => [EditorGroup],
            _ => [],
        }));

    public async Task<(List<User> Users, List<AuditEntry> Audit)> StoredAsync()
    {
        await using var scope = App.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<CmdbDbContext>();
        return (await db.Users.AsNoTracking().ToListAsync(), await db.AuditLog.AsNoTracking().ToListAsync());
    }

    public void Dispose()
    {
        _app?.Dispose();
        Provider.Dispose();
    }

    private sealed class QueueLogger(ConcurrentQueue<string> log) : ILoggerProvider, ILogger
    {
        public ILogger CreateLogger(string categoryName) => this;

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            log.Enqueue($"{logLevel}: {formatter(state, exception)} {exception}");

        public void Dispose()
        {
        }
    }
}
