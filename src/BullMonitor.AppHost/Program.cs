using Aspire.Hosting;

var builder = DistributedApplication.CreateBuilder(args);

// Existing SQL Server — resolved from connection string in appsettings / secrets.
// The name "BullMonitor" must match the ConnectionStrings key used by BullMonitor.Api.
var sqlServer = builder.AddConnectionString("BullMonitor");

// Redis — started as a local container for development.
// In production, replace with builder.AddConnectionString("redis").
var redis = builder.AddRedis("redis");

var api = builder.AddProject<Projects.BullMonitor_Api>("api")
    .WithReference(sqlServer)
    .WithReference(redis)
    .WithExternalHttpEndpoints();

// Angular dev server — runs `npm start` (ng serve) from the ui/ folder.
// proxy.conf.js inside ui/ reads services__api__http__0 to forward /api calls to the API.
builder.AddNpmApp("ui", "../../ui")
    .WithReference(api)
    .WithHttpEndpoint(port: 4200, isProxied: false)
    .WithExternalHttpEndpoints();

builder.Build().Run();
