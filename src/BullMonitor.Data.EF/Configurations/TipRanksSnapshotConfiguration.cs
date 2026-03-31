using BullMonitor.Data.Abstractions.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BullMonitor.Data.EF.Configurations;

public class TipRanksSnapshotConfiguration : IEntityTypeConfiguration<TipRanksSnapshot>
{
    public void Configure(EntityTypeBuilder<TipRanksSnapshot> builder)
    {
        builder.ToTable("TipRanksSnapshots");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.AllConsensus).HasMaxLength(50);
        builder.Property(x => x.BestConsensus).HasMaxLength(50);
        builder.Property(x => x.AiRating).HasMaxLength(50);
        builder.Property(x => x.SentimentLabel).HasMaxLength(20);

        builder.Property(x => x.AllPriceTarget).HasPrecision(18, 4);
        builder.Property(x => x.AllHighPriceTarget).HasPrecision(18, 4);
        builder.Property(x => x.AllLowPriceTarget).HasPrecision(18, 4);
        builder.Property(x => x.AllUpsidePercent).HasPrecision(18, 4);

        builder.Property(x => x.BestPriceTarget).HasPrecision(18, 4);
        builder.Property(x => x.BestHighPriceTarget).HasPrecision(18, 4);
        builder.Property(x => x.BestLowPriceTarget).HasPrecision(18, 4);
        builder.Property(x => x.BestUpsidePercent).HasPrecision(18, 4);

        builder.Property(x => x.SentimentScore).HasPrecision(8, 6);
        builder.Property(x => x.SentimentPositiveRatio).HasPrecision(8, 6);
        builder.Property(x => x.SentimentNegativeRatio).HasPrecision(8, 6);
        builder.Property(x => x.BuzzRatio).HasPrecision(18, 4);

        builder.Property(x => x.EpsReported).HasPrecision(18, 4);
        builder.Property(x => x.EpsEstimate).HasPrecision(18, 4);
        builder.Property(x => x.EpsForecast).HasPrecision(18, 4);
        builder.Property(x => x.ForwardPeRatio).HasPrecision(18, 4);
        builder.Property(x => x.ForwardPsRatio).HasPrecision(18, 4);

        builder
            .HasIndex(x => new { x.StockId, x.SyncDate })
            .IsUnique()
            .HasDatabaseName("IX_TipRanksSnapshot_Unique_Per_Stock_Date");

        builder.HasIndex(x => x.SyncDate);
        builder.HasIndex(x => x.AiScore);
    }
}
