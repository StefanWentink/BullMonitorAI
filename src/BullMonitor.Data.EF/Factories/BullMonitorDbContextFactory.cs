using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace BullMonitor.Data.EF.Factories;

internal sealed class BullMonitorDbContextFactory(IConfiguration configuration)
    : DbContextFactory<BullMonitorDbContext>(configuration)
{
    protected override string ConnectionStringName => "BullMonitor";

    protected override BullMonitorDbContext CreateContextInstance(DbContextOptions<BullMonitorDbContext> options)
    {
        return new BullMonitorDbContext(options);
    }
}
