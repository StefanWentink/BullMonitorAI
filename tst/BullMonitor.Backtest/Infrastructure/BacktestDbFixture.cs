using BullMonitor.Common.Interfaces;
using BullMonitor.Data.EF;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace BullMonitor.Backtest.Infrastructure;

/// <summary>
/// Shared xUnit fixture that bootstraps a real DB connection for backtesting.
/// Reused across all test classes via <c>IClassFixture</c> or <c>ICollectionFixture</c>.
/// </summary>
public sealed class BacktestDbFixture : IAsyncLifetime
{
    private string _connectionString = null!;
    private DbContextFactory? _factory;

    public Task InitializeAsync()
    {
        var config = new ConfigurationBuilder()
            .SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile("appsettings.json", optional: false)
            .AddJsonFile("appsettings.Local.json", optional: true)
            .Build();

        _connectionString = config.GetConnectionString("BullMonitor")
            ?? throw new InvalidOperationException("Connection string 'BullMonitor' not found in appsettings.json");

        _factory = new DbContextFactory(_connectionString);
        return Task.CompletedTask;
    }

    public Task DisposeAsync() => Task.CompletedTask;

    internal IFactory<BullMonitorDbContext> Factory => _factory
        ?? throw new InvalidOperationException("Fixture not initialized");

    internal sealed class DbContextFactory(string ConnectionString) : IFactory<BullMonitorDbContext>
    {
        public Task<BullMonitorDbContext> Create(CancellationToken cancellationToken)
        {
            var options = new DbContextOptionsBuilder<BullMonitorDbContext>()
                .UseSqlServer(ConnectionString, sql =>
                {
                    sql.EnableRetryOnFailure(3);
                    sql.CommandTimeout(300);
                })
                .UseQueryTrackingBehavior(QueryTrackingBehavior.NoTracking)
                .Options;

            return Task.FromResult(new BullMonitorDbContext(options));
        }
    }
}
