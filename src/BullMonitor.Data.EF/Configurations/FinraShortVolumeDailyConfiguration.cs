using BullMonitor.Data.Abstractions.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BullMonitor.Data.EF.Configurations;

internal class FinraShortVolumeDailyConfiguration : IEntityTypeConfiguration<FinraShortVolumeDaily>
{
    public void Configure(EntityTypeBuilder<FinraShortVolumeDaily> builder)
    {
        builder.ToTable("FinraShortVolumeDaily");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.ShortVolumeRatio).HasPrecision(18, 6);
        builder.Property(x => x.Date).HasColumnName("TradeDate");

        // One aggregated row per stock per trade date.
        builder
            .HasIndex(x => new { x.StockId, x.Date })
            .IsUnique()
            .HasDatabaseName("IX_FinraShortVolumeDaily_Unique_Per_Stock_Date");

        builder
            .HasOne(x => x.Stock)
            .WithMany(s => s.ShortVolumeDaily)
            .HasForeignKey(x => x.StockId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
