var builder = DistributedApplication.CreateBuilder(args);

// Development database: a separate SignalForge database on the existing SQL Server instance; never BullMonitor's.
var database = builder.AddConnectionString("signalforge");

var worker = builder.AddProject<Projects.SignalForge_Sync_Worker>("sync-worker")
    .WithReference(database)
    .WithEnvironment("SignalForge__MigrateOnStartup", "false");

builder.AddProject<Projects.SignalForge_Portal_Api>("portal")
    .WithReference(database)
    .WaitFor(worker)
    .WithExternalHttpEndpoints();

await builder.Build().RunAsync();
