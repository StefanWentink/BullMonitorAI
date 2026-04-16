using System.Text.Json.Serialization;
using BullMonitor.Application.Extensions;
using BullMonitor.Data.Abstractions.Extensions;
using BullMonitor.Data.Analysis.Extensions;
using BullMonitor.Data.EF.Extensions;
using BullMonitor.Data.Seeding.Extensions;
using BullMonitor.Mine.FinancialModelingPrep;
using BullMonitor.Mine.Finra;
using BullMonitor.Mine.Fred;
using BullMonitor.Mine.TipRanks;
using BullMonitor.Mine.YahooFinance;
using BullMonitor.Mine.Zacks;
using BullMonitor.Services.Stock.Extensions;
using BullMonitor.Api.Endpoints;
using BullMonitor.Api.Services;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

builder.Configuration
    .AddJsonFile("appsettings.Local.json", optional: true, reloadOnChange: true);

builder.Services.AddYahooFinanceProviders(builder.Configuration);
builder.Services.AddFinancialModelingPrepProviders(builder.Configuration);
builder.Services.AddZacksProviders(builder.Configuration);
builder.Services.AddTipRanksProviders(builder.Configuration);
builder.Services.AddFredProvider(builder.Configuration);
builder.Services.AddFinraProviders(builder.Configuration);
builder.Services.AddStockServices(builder.Configuration);
builder.Services.AddApplication();
builder.Services.AddHostedService<StartupSyncService>();

builder.Services
    .AddBullMonitorDbContext(builder.Configuration)
    .AddDataContext(builder.Configuration)
    .AddDatabaseSeeding(builder.Configuration)
    .AddStockAnalysis(builder.Configuration)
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

app.MapAnalysisEndpoints();
app.MapStockEndpoints();
app.MapSyncEndpoints();
app.MapPortfolioEndpoints();
app.MapReferenceEndpoints();
app.MapRateEndpoints();
app.MapMacroEndpoints();

await app.RunAsync();
