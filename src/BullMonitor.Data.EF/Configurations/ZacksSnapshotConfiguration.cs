using BullMonitor.Data.Abstractions.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BullMonitor.Data.EF.Configurations;

internal class ZacksSnapshotConfiguration : IEntityTypeConfiguration<ZacksRating>
{
    public void Configure(EntityTypeBuilder<ZacksRating> builder)
    {
        builder.ToTable("ZacksSnapshots");

        builder.HasKey(x => x.Id);

        builder
            .Property(x => x.ZacksRankText)
            .HasMaxLength(50);

        builder.Property(x => x.Last).HasPrecision(18, 4);
        builder.Property(x => x.PreviousClose).HasPrecision(18, 4);
        builder.Property(x => x.Change).HasPrecision(18, 4);
        builder.Property(x => x.ChangePercent).HasPrecision(18, 4);
        builder.Property(x => x.ForwardPeRatio).HasPrecision(18, 4);
        builder.Property(x => x.TrailingEps).HasPrecision(18, 4);
        builder.Property(x => x.DividendYield).HasPrecision(18, 4);
        builder.Property(x => x.MarketCap).HasPrecision(28, 4);
        builder.Property(x => x.FiftyTwoWeekHigh).HasPrecision(18, 4);
        builder.Property(x => x.FiftyTwoWeekLow).HasPrecision(18, 4);
        builder.Property(x => x.Volatility).HasPrecision(18, 6);
        builder.Property(x => x.AfterHoursPrice).HasPrecision(18, 4);
        builder.Property(x => x.AfterHoursChangePercent).HasPrecision(18, 4);

        builder.Property(x => x.EpsCurrentYearEstimate).HasPrecision(18, 4);
        builder.Property(x => x.EpsNextYearEstimate).HasPrecision(18, 4);
        builder.Property(x => x.EpsLatestSurprise).HasPrecision(18, 4);

        builder.Property(x => x.Date).HasColumnName("SyncDate");
        builder.Property(x => x.LastCheckedOn).IsRequired(false);

        builder
            .HasIndex(x => new { x.StockId, x.Date })
            .IsUnique()
            .HasDatabaseName("IX_ZacksSnapshot_Unique_Per_Stock_Date");

        builder.HasIndex(x => x.Date);
        builder.HasIndex(x => x.LastCheckedOn);
        builder.HasIndex(x => x.ZacksRank);
    }
}
