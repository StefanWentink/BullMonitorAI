using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace SignalForge.Infrastructure.Persistence.Configurations;

internal sealed class SnapshotCoverageConfiguration : IEntityTypeConfiguration<SnapshotCoverageRecord>
{
    public void Configure(EntityTypeBuilder<SnapshotCoverageRecord> builder)
    {
        builder.ToTable("SnapshotCoverage");
        builder.HasKey(coverage => coverage.ScopeKeyHash);
        builder.Property(coverage => coverage.ScopeKeyHash).HasColumnType("binary(32)").ValueGeneratedNever();
        builder.Property(coverage => coverage.Source).HasMaxLength(100).IsRequired();
        builder.Property(coverage => coverage.Dataset).HasMaxLength(100).IsRequired();
        builder.Property(coverage => coverage.Entity).HasMaxLength(200).IsRequired();
        builder.Property(coverage => coverage.Scope).HasMaxLength(400).IsRequired();
        builder.Property(coverage => coverage.Status).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(coverage => coverage.ErrorCode).HasMaxLength(100);
        builder.Property(coverage => coverage.Version).IsRowVersion();
        builder.HasIndex(coverage => new { coverage.Source, coverage.Dataset, coverage.Entity });
        builder.HasIndex(coverage => coverage.ClaimExpiresAt);
        builder.HasIndex(coverage => coverage.LastJobId);
    }
}
