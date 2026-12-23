using Microsoft.EntityFrameworkCore;

namespace SignalForge.Infrastructure.Persistence;

internal sealed class SignalForgeDbContext(DbContextOptions<SignalForgeDbContext> options) : DbContext(options)
{
    internal DbSet<SyncJobRecord> SyncJobs => Set<SyncJobRecord>();
    internal DbSet<DataSourceRecord> DataSources => Set<DataSourceRecord>();
    internal DbSet<RetrievalRecord> Retrievals => Set<RetrievalRecord>();
    internal DbSet<FinraFileRecord> FinraFiles => Set<FinraFileRecord>();
    internal DbSet<FinraVolumeRecord> FinraVolumes => Set<FinraVolumeRecord>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(SignalForgeDbContext).Assembly);
    }
}
