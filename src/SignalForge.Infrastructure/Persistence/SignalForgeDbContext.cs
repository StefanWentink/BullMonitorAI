using Microsoft.EntityFrameworkCore;

namespace SignalForge.Infrastructure.Persistence;

internal sealed class SignalForgeDbContext(DbContextOptions<SignalForgeDbContext> options) : DbContext(options)
{
    internal DbSet<SyncJobRecord> SyncJobs => Set<SyncJobRecord>();
    internal DbSet<DataSourceRecord> DataSources => Set<DataSourceRecord>();
    internal DbSet<RetrievalRecord> Retrievals => Set<RetrievalRecord>();
    internal DbSet<FinraFileRecord> FinraFiles => Set<FinraFileRecord>();
    internal DbSet<FinraVolumeRecord> FinraVolumes => Set<FinraVolumeRecord>();
    internal DbSet<SnapshotCoverageRecord> SnapshotCoverage => Set<SnapshotCoverageRecord>();
    internal DbSet<IssuerRecord> Issuers => Set<IssuerRecord>();
    internal DbSet<SecurityRecord> Securities => Set<SecurityRecord>();
    internal DbSet<SecurityIssuerEvidenceRecord> SecurityIssuerEvidence => Set<SecurityIssuerEvidenceRecord>();
    internal DbSet<SecurityListingEvidenceRecord> SecurityListingEvidence => Set<SecurityListingEvidenceRecord>();
    internal DbSet<ReferenceIdentifierEvidenceRecord> ReferenceIdentifierEvidence => Set<ReferenceIdentifierEvidenceRecord>();
    internal DbSet<ClassificationSchemeRecord> ClassificationSchemes => Set<ClassificationSchemeRecord>();
    internal DbSet<ClassificationNodeRecord> ClassificationNodes => Set<ClassificationNodeRecord>();
    internal DbSet<IssuerClassificationEvidenceRecord> IssuerClassificationEvidence => Set<IssuerClassificationEvidenceRecord>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(SignalForgeDbContext).Assembly);
    }
}
