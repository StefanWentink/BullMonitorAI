using BullMonitor.Data.Abstractions.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BullMonitor.Data.EF.Configurations;

internal class StockScoreHistoryConfiguration : IEntityTypeConfiguration<StockScoreHistory>
{
    public void Configure(EntityTypeBuilder<StockScoreHistory> builder)
    {
        builder.ToTable("StockScoreHistory");

        builder.HasKey(x => x.Id);

        builder.HasIndex(x => new { x.StockId, x.SnapshotDate })
            .IsUnique();

        builder.HasIndex(x => x.SnapshotDate);
        builder.HasIndex(x => x.FinalScore);

        builder.Property(x => x.FoundationBreakdown).HasColumnType("nvarchar(max)");
        builder.Property(x => x.CurrentSignalBreakdown).HasColumnType("nvarchar(max)");
        builder.Property(x => x.SignalMomentumBreakdown).HasColumnType("nvarchar(max)");
        builder.Property(x => x.RelativePositioningBreakdown).HasColumnType("nvarchar(max)");

        builder
            .HasOne(x => x.Stock)
            .WithMany()
            .HasForeignKey(x => x.StockId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
