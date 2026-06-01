using BullMonitor.Data.Abstractions.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BullMonitor.Data.EF.Configurations;

internal class FinvizSnapshotConfiguration : IEntityTypeConfiguration<FinvizSnapshot>
{
    public void Configure(EntityTypeBuilder<FinvizSnapshot> builder)
    {
        builder.ToTable("FinvizSnapshots");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.EarningsDate).HasMaxLength(30);
        builder.Property(x => x.EarningsDateTiming).HasMaxLength(10);

        builder.Property(x => x.PeRatio).HasPrecision(18, 4);
        builder.Property(x => x.ForwardPeRatio).HasPrecision(18, 4);
        builder.Property(x => x.PegRatio).HasPrecision(18, 4);
        builder.Property(x => x.PriceToBook).HasPrecision(18, 4);
        builder.Property(x => x.PriceToSales).HasPrecision(18, 4);
        builder.Property(x => x.MarketCap).HasPrecision(28, 4);
        builder.Property(x => x.DebtToEquity).HasPrecision(18, 4);
        builder.Property(x => x.LtDebtToEquity).HasPrecision(18, 4);
        builder.Property(x => x.QuickRatio).HasPrecision(18, 4);
        builder.Property(x => x.CurrentRatio).HasPrecision(18, 4);
        builder.Property(x => x.AnalystTargetPrice).HasPrecision(18, 4);
        builder.Property(x => x.Price).HasPrecision(18, 4);
        builder.Property(x => x.FiftyTwoWeekHigh).HasPrecision(18, 4);
        builder.Property(x => x.FiftyTwoWeekLow).HasPrecision(18, 4);
        builder.Property(x => x.Atr14).HasPrecision(18, 4);

        builder.Property(x => x.Date).HasColumnName("SyncDate");
        builder.Property(x => x.LastCheckedOn).IsRequired(false);

        builder
            .HasIndex(x => new { x.StockId, x.Date })
            .IsUnique()
            .HasDatabaseName("IX_FinvizSnapshot_Unique_Per_Stock_Date");

        builder.HasIndex(x => x.Date);
        builder.HasIndex(x => x.LastCheckedOn);
        builder.HasIndex(x => x.Rsi14);
        builder.HasIndex(x => x.AnalystRecommendation);

        builder
            .HasOne(x => x.Stock)
            .WithMany(s => s.FinvizSnapshots)
            .HasForeignKey(x => x.StockId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
