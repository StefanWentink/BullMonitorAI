using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace SignalForge.Infrastructure.Persistence.Configurations;

internal sealed class SyncJobConfiguration : IEntityTypeConfiguration<SyncJobRecord>
{
    public void Configure(EntityTypeBuilder<SyncJobRecord> builder)
    {
        builder.ToTable("SyncJobs");
        builder.HasKey(job => job.Id);
        builder.Property(job => job.Id).ValueGeneratedNever();
        builder.Property(job => job.Source).HasMaxLength(100).IsRequired();
        builder.Property(job => job.Status).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(job => job.FromDate).HasColumnType("date");
        builder.Property(job => job.ToDate).HasColumnType("date");
        builder.Property(job => job.Stage).HasMaxLength(100).IsRequired();
        builder.Property(job => job.ErrorCode).HasMaxLength(100);
        builder.Property(job => job.ErrorMessage).HasMaxLength(2000);
        builder.Property(job => job.Version).IsRowVersion();
        builder.HasIndex(job => new { job.Status, job.CreatedAt });
        builder.HasIndex(job => job.Source).IsUnique().HasFilter("[Status] IN ('Queued', 'Running')");
        builder.HasIndex(job => job.CreatedAt);
    }
}
