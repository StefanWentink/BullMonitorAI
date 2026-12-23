using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace SignalForge.Infrastructure.Persistence.Configurations;

internal sealed class RetrievalConfiguration : IEntityTypeConfiguration<RetrievalRecord>
{
    public void Configure(EntityTypeBuilder<RetrievalRecord> builder)
    {
        builder.ToTable("Retrievals");
        builder.HasKey(retrieval => retrieval.Id);
        builder.Property(retrieval => retrieval.Id).ValueGeneratedNever();
        builder.Property(retrieval => retrieval.SourceKey).HasMaxLength(100).IsRequired();
        builder.Property(retrieval => retrieval.Origin).HasMaxLength(2048).IsRequired();
        builder.Property(retrieval => retrieval.ContentHash).HasColumnType("binary(32)").IsRequired();
        builder.HasIndex(retrieval => new { retrieval.SourceKey, retrieval.Origin, retrieval.RetrievedAt });
        builder.HasIndex(retrieval => new { retrieval.SourceKey, retrieval.ContentHash });
        builder.HasOne(retrieval => retrieval.Source).WithMany().HasForeignKey(retrieval => retrieval.SourceKey).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(retrieval => retrieval.Job).WithMany().HasForeignKey(retrieval => retrieval.JobId).OnDelete(DeleteBehavior.Restrict);
    }
}
