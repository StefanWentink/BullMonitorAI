using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.Configuration;

namespace BullMonitor.Data.EF.Factories;

internal class BullMonitorDbContextDesignTimeFactory : IDesignTimeDbContextFactory<BullMonitorDbContext>
{
    public BullMonitorDbContext CreateDbContext(string[] args)
    {
        // Find the API project's directory (where appsettings.json lives)
        var currentDir = Directory.GetCurrentDirectory();
        var apiProjectPath = Path.Combine(currentDir, "src", "BullMonitor.Api");

        // If we're already in the API project, use current directory
        if (!Directory.Exists(apiProjectPath))
        {
            apiProjectPath = currentDir;
        }

        var configuration = new ConfigurationBuilder()
            .SetBasePath(apiProjectPath)
            .AddJsonFile("appsettings.json", optional: true)
            .AddJsonFile("appsettings.Development.json", optional: true)
            .AddJsonFile("appsettings.Local.json", optional: true)  // ✅ Added Local.json
            .AddEnvironmentVariables()
            .Build();

        var optionsBuilder = new DbContextOptionsBuilder<BullMonitorDbContext>();

        var connectionString = configuration.GetConnectionString("BullMonitor")
            ?? "Server=.;Database=BullMonitor;Integrated Security=true;TrustServerCertificate=true;Encrypt=false;";

        Console.WriteLine($"[DesignTimeFactory] Using connection string: {connectionString.Replace("Integrated Security=true", "Integrated Security=***")}");

        optionsBuilder.UseSqlServer(connectionString, sqlOptions =>
        {
            sqlOptions.EnableRetryOnFailure(
                maxRetryCount: 5,
                maxRetryDelay: TimeSpan.FromSeconds(30),
                errorNumbersToAdd: null);
            sqlOptions.CommandTimeout(60);
        });

        return new BullMonitorDbContext(optionsBuilder.Options);
    }
}
