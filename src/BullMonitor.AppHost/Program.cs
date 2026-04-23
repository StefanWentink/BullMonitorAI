var builder = DistributedApplication.CreateBuilder(args);

// Existing SQL Server — resolved from connection string in appsettings / secrets.
// The name "BullMonitor" must match the ConnectionStrings key used by BullMonitor.Api.
var sqlServer = builder.AddConnectionString("BullMonitor");

// Redis — started as a local container for development.
// In production, replace with builder.AddConnectionString("redis").
var redis = builder.AddRedis("redis");

builder.AddProject<Projects.BullMonitor_Api>("api")
    .WithReference(sqlServer)
    .WithReference(redis)
    .WithExternalHttpEndpoints();

builder.Build().Run();
