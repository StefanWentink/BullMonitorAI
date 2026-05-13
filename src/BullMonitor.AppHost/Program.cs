using Aspire.Hosting;

var builder = DistributedApplication.CreateBuilder(args);

// Existing SQL Server — resolved from connection string in appsettings / secrets.
// The name "BullMonitor" must match the ConnectionStrings key used by all services.
var sqlServer = builder.AddConnectionString("BullMonitor");

// Redis — started as a local container for development.
var redis = builder.AddRedis("redis");

// ── API (portal reads + ML inference) — auto-starts ──────────────────────────
var api = builder.AddProject<Projects.BullMonitor_Api>("api")
    .WithReference(sqlServer)
    .WithReference(redis)
    .WithExternalHttpEndpoints();

// ── SyncWorker (data sync + seeding) — manual start ─────────────────────────
var syncWorker = builder.AddProject<Projects.BullMonitor_SyncWorker>("sync-worker")
    .WithReference(sqlServer)
    .WithReference(redis)
    .WithHttpEndpoint(port: 6001, name: "sync-http")
    .WithExternalHttpEndpoints()
    .ExcludeFromManifest();

// ── MlWorker (ML training) — manual start ────────────────────────────────────
var mlWorker = builder.AddProject<Projects.BullMonitor_MlWorker>("ml-worker")
    .WithReference(sqlServer)
    .WithReference(redis)
    .WithHttpEndpoint(port: 6002, name: "ml-http")
    .WithExternalHttpEndpoints()
    .ExcludeFromManifest();

// Angular dev server — runs `npm start` (ng serve) from the ui/ folder.
// proxy.conf.js routes /api/sync → SyncWorker, /api/ml/train* → MlWorker, rest → API.
builder.AddNpmApp("ui", "../../ui")
    .WithReference(api)
    .WithReference(syncWorker)
    .WithReference(mlWorker)
    .WithHttpEndpoint(port: 4200, isProxied: false)
    .WithExternalHttpEndpoints();

builder.Build().Run();
