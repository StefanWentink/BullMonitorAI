using System.Text.Json.Serialization;
using BullMonitor.Data.Abstractions.Extensions;
using BullMonitor.Data.EF.Extensions;
using BullMonitor.ML.Extensions;
using BullMonitor.MlWorker.Endpoints;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();

builder.Configuration
    .AddJsonFile("appsettings.Local.json", optional: true, reloadOnChange: true);

if (builder.Configuration.GetConnectionString("redis") is not null)
    builder.AddRedisDistributedCache("redis");
else
    builder.Services.AddDistributedMemoryCache();

builder.Services
    .AddBullMonitorDbContext(builder.Configuration)
    .AddDataContext(builder.Configuration)
    .AddMlScoring(builder.Configuration)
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
app.MapMlTrainingEndpoints();

await app.RunAsync();
