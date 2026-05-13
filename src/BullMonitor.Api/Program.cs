using System.Text.Json.Serialization;
using BullMonitor.Api.Endpoints;
using BullMonitor.Application.Extensions;
using BullMonitor.Data.Abstractions.Extensions;
using BullMonitor.Data.Analysis.Extensions;
using BullMonitor.Data.EF.Extensions;
using BullMonitor.Data.Seeding.Extensions;
using BullMonitor.ML.Extensions;
using BullMonitor.Services.Stock.Services;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();

builder.Configuration
    .AddJsonFile("appsettings.Local.json", optional: true, reloadOnChange: true);

// SyncProgressService is needed for score snapshot/backfill progress tracking.
// All import/sync services run in SyncWorker — the frontend proxy routes /api/sync/* there.
builder.Services.AddSingleton<SyncProgressService>();

// When running via AppHost, Aspire injects the Redis connection string.
// When running standalone (F5 without AppHost), fall back to in-memory distributed cache.
if (builder.Configuration.GetConnectionString("redis") is not null)
    builder.AddRedisDistributedCache("redis");
else
    builder.Services.AddDistributedMemoryCache();

builder.Services
    .AddBullMonitorDbContext(builder.Configuration)
    .AddDataContext(builder.Configuration)
    .AddDatabaseSeeding(builder.Configuration)
    .AddStockAnalysis(builder.Configuration)
    .AddApplicationQueries()
    .AddMlScoring(builder.Configuration)
    .AddOpenApi();

// EF navigation properties create cycles (e.g. ZacksRating → Stock → ZacksRatings).
// IgnoreCycles writes null at the point of a back-reference instead of recursing infinitely.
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

app.MapAnalysisEndpoints();
app.MapStockEndpoints();
app.MapPortfolioEndpoints();
app.MapReferenceEndpoints();
app.MapRateEndpoints();
app.MapMacroEndpoints();
app.MapMlEndpoints();

// Sync, ML training, and seed endpoints are served by SyncWorker and MlWorker respectively.
// The frontend proxy routes /api/sync/* → SyncWorker:5001, /api/ml/train* → MlWorker:5002.

await app.RunAsync();
