using System.Text.Json.Serialization;
using BullMonitor.Application.Extensions;
using BullMonitor.Data.Abstractions.Extensions;
using BullMonitor.Data.Analysis.Extensions;
using BullMonitor.Data.EF.Extensions;
using BullMonitor.Data.Seeding.Extensions;
using BullMonitor.Mine.Edgar;
using BullMonitor.Mine.Finra;
using BullMonitor.Mine.Finviz;
using BullMonitor.Mine.Fred;
using BullMonitor.Mine.Polygon;
using BullMonitor.Mine.TipRanks;
using BullMonitor.Mine.YahooFinance;
using BullMonitor.Mine.Zacks;
using BullMonitor.Services.Stock.Extensions;
using BullMonitor.SyncWorker.Endpoints;
using BullMonitor.SyncWorker.Services;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();

builder.Configuration
    .AddJsonFile("appsettings.Local.json", optional: true, reloadOnChange: true);

// Mining providers — one per external data source.
builder.Services.AddYahooFinanceProviders(builder.Configuration);
builder.Services.AddZacksProviders(builder.Configuration);
builder.Services.AddTipRanksProviders(builder.Configuration);
builder.Services.AddFredProvider(builder.Configuration);
builder.Services.AddFinraProviders(builder.Configuration);
builder.Services.AddEdgarProviders(builder.Configuration);
builder.Services.AddFinvizProviders(builder.Configuration);
builder.Services.AddPolygon(builder.Configuration);

// Stock import/sync services.
builder.Services.AddStockServices(builder.Configuration);
builder.Services.AddHostedService<StartupSyncService>();

if (builder.Configuration.GetConnectionString("redis") is not null)
    builder.AddRedisDistributedCache("redis");
else
    builder.Services.AddDistributedMemoryCache();

builder.Services
    .AddBullMonitorDbContext(builder.Configuration)
    .AddDataContext(builder.Configuration)
    .AddDatabaseSeeding(builder.Configuration)
    .AddApplicationCommands()
    .AddStockAnalysis(builder.Configuration)
    .AddOpenApi();

builder.Services.ConfigureHttpJsonOptions(o =>
    o.SerializerOptions.ReferenceHandler = ReferenceHandler.IgnoreCycles);

builder.Services.AddCors(o => o.AddDefaultPolicy(p =>
    p.WithOrigins("http://localhost:4200")
     .AllowAnyHeader()
     .AllowAnyMethod()));

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference();
}

app.UseCors();
app.MapDefaultEndpoints();
app.MapSyncEndpoints();
app.MapSeedEndpoints();
app.MapMaintenanceEndpoints();
app.MapScoreHistoryEndpoints();

await app.RunAsync();
