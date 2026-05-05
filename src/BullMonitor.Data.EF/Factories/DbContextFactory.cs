using System.Diagnostics.CodeAnalysis;
using BullMonitor.Common.Interfaces;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.Configuration;

namespace BullMonitor.Data.EF.Factories;

/// <summary>
/// Base class for all Sql related context factories based on <see cref="IDesignTimeDbContextFactory{TContext}"/>
/// Use the factory to create DbContext in-line based on settings in the Configuration.
/// - Allows settings like retry, connection pool sizes and many more
/// - Enforces stateless Contexts (No-Tracking)
/// - Enables parallel database transactions
/// </summary>
/// <typeparam name="TContext"></typeparam>
[ExcludeFromCodeCoverage(Justification = "Not testable, SQL connection is undesirable in the pipeline.")]
public abstract class DbContextFactory<TContext>(IConfiguration configuration)
    : IDesignTimeDbContextFactory<TContext>
    , IFactory<TContext>
    where TContext : DbContext
{
    protected IConfiguration Configuration { get; } = configuration;

    protected abstract string ConnectionStringName { get; }

    public TContext CreateDbContext(string[] args)
    {
        var optionsBuilder = new DbContextOptionsBuilder<TContext>();
        ConfigureDbContext(optionsBuilder);
        return CreateContextInstance(optionsBuilder.Options);
    }

    public Task<TContext> Create(CancellationToken cancellationToken)
    {
        var optionsBuilder = new DbContextOptionsBuilder<TContext>();
        ConfigureDbContext(optionsBuilder);
        var context = CreateContextInstance(optionsBuilder.Options);
        return Task.FromResult(context);
    }

    protected virtual void ConfigureDbContext(DbContextOptionsBuilder<TContext> optionsBuilder)
    {
        var connectionString = Configuration.GetConnectionString(ConnectionStringName)
            ?? throw new InvalidOperationException($"Connection string '{ConnectionStringName}' not found.");

        optionsBuilder.UseSqlServer(connectionString, sqlOptions =>
        {
            sqlOptions.EnableRetryOnFailure(
                maxRetryCount: 5,
                maxRetryDelay: TimeSpan.FromSeconds(30),
                errorNumbersToAdd: null);
            // Full-universe split-query (18 SQL statements × 7k+ stocks) routinely takes
            // 60–90 s on a local SQL Server instance.  180 s gives comfortable headroom
            // without masking genuine deadlocks (those surface as SqlException, not timeout).
            sqlOptions.CommandTimeout(180);
        });

        optionsBuilder.UseQueryTrackingBehavior(QueryTrackingBehavior.NoTracking);
    }

    protected abstract TContext CreateContextInstance(DbContextOptions<TContext> options);
}
