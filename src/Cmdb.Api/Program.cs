using System.Text.Json.Serialization;
using Cmdb.Api;
using Cmdb.Api.Errors;
using Cmdb.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

builder.Services
    .AddControllers()
    .AddJsonOptions(options => options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter(namingPolicy: null, allowIntegerValues: false)));
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<CmdbExceptionHandler>();
builder.Services.AddOpenApi();
builder.Services.AddCmdbApplication();
builder.Services.AddCmdbPersistence(builder.Configuration);

var app = builder.Build();

await app.Services.InitializeCmdbDatabaseAsync().ConfigureAwait(false);

app.UseExceptionHandler();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();
app.UseAuthorization();

app.MapGet("/api/health", () => Results.Ok(new { status = "ok" }));
app.MapControllers();

await app.RunAsync().ConfigureAwait(false);

/// <summary>Exposed so integration tests can use WebApplicationFactory&lt;Program&gt;.</summary>
public partial class Program;
