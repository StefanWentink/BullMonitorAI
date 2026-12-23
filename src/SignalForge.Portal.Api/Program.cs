using System.Text.Json.Serialization;
using SignalForge.Infrastructure;
using SignalForge.Portal.Api.Endpoints;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("signalforge")
    ?? throw new InvalidOperationException("Connection string 'signalforge' is not configured. Start the portal through the AppHost or set ConnectionStrings:signalforge.");

builder.Services.AddHealthChecks();
builder.Services.AddSignalForgePersistence(connectionString);
builder.Services.ConfigureHttpJsonOptions(options => options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

var app = builder.Build();

app.UseDefaultFiles();
app.UseStaticFiles();
app.MapHealthChecks("/health");
app.MapResearchEndpoints();
app.MapSyncEndpoints();

await app.RunAsync();
