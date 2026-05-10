using BullMonitor.Common.Interfaces;
using BullMonitor.Data.EF;
using BullMonitor.Data.EF.Queries;
using BullMonitor.Data.Abstractions.Interfaces;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace BullMonitor.Data.EF.Tests.Infrastructure;

/// <summary>
/// Shared xUnit fixture that bootstraps a real DB connection for integration tests.
/// Reads connection string from appsettings.json / appsettings.Local.json.
/// </summary>
public sealed class IntegrationDbFixture : IAsyncLifetime
{
    private DbContextFactory? _factory;

    public Task InitializeAsync()
    {
        var config = new ConfigurationBuilder()
            .SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile("appsettings.json", optional: false)
            .AddJsonFile("appsettings.Local.json", optional: true)
            .Build();

        var connectionString = config.GetConnectionString("BullMonitor")
            ?? throw new InvalidOperationException("Connection string 'BullMonitor' not found.");

        _factory = new DbContextFactory(connectionString);
        return Task.CompletedTask;
    }

    public Task DisposeAsync() => Task.CompletedTask;

    internal IFactory<BullMonitorDbContext> Factory => _factory
        ?? throw new InvalidOperationException("Fixture not initialized.");

    /// <summary>Creates an <see cref="EntityQuery{T}"/> backed by the real database.</summary>
    internal EntityQuery<T> CreateQuery<T>() where T : class
        => new(Factory);

    private sealed class DbContextFactory(string ConnectionString) : IFactory<BullMonitorDbContext>
    {
        public Task<BullMonitorDbContext> Create(CancellationToken cancellationToken)
        {
            var options = new DbContextOptionsBuilder<BullMonitorDbContext>()
                .UseSqlServer(ConnectionString, sql =>
                {
                    sql.EnableRetryOnFailure(3);
                    sql.CommandTimeout(60);
                })
                .UseQueryTrackingBehavior(QueryTrackingBehavior.NoTracking)
                .Options;

            return Task.FromResult(new BullMonitorDbContext(options));
        }
    }
}
