using SignalForge.Infrastructure;

var builder = Host.CreateApplicationBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("signalforge")
    ?? throw new InvalidOperationException("Connection string 'signalforge' is not configured. Start the worker through the AppHost or set ConnectionStrings:signalforge.");

builder.Services.AddSignalForgeSyncWorker(
    connectionString,
    builder.Configuration.GetValue<bool>("SignalForge:MigrateOnStartup"));

await builder.Build().RunAsync();
