using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace SignalForge.Infrastructure.Persistence;

internal sealed class SignalForgeDesignTimeDbContextFactory : IDesignTimeDbContextFactory<SignalForgeDbContext>
{
    public SignalForgeDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<SignalForgeDbContext>()
            .UseSqlServer("Server=signalforge-design-time.invalid;Database=SignalForgeDesignTime;Integrated Security=true;TrustServerCertificate=true")
            .Options;
        return new SignalForgeDbContext(options);
    }
}
