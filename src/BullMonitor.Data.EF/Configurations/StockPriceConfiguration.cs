using BullMonitor.Data.Abstractions.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BullMonitor.Data.EF.Configurations;

internal class StockPriceConfiguration : IEntityTypeConfiguration<StockPrice>
{
    public void Configure(EntityTypeBuilder<StockPrice> builder)
    {
        builder.ToTable("StockPrices", t =>
        {
            t.HasCheckConstraint("CK_StockPrice_High_GreaterOrEqual_Low", "[High] >= [Low]");
            t.HasCheckConstraint("CK_StockPrice_Volume_NonNegative", "[Volume] >= 0");
            t.HasCheckConstraint("CK_StockPrice_Prices_Positive", "[High] > 0 AND [Low] >= 0 AND [Open] >= 0 AND [Close] > 0");
        });

        builder.HasKey(x => x.Id);

        builder
            .Property(x => x.Open)
            .HasPrecision(18, 4);

        builder
            .Property(x => x.High)
            .HasPrecision(18, 4);

        builder
            .Property(x => x.Low)
            .HasPrecision(18, 4);

        builder
            .Property(x => x.Close)
            .HasPrecision(18, 4);

        builder
            .Property(x => x.AdjustedClose)
            .HasPrecision(18, 4);

        builder
            .HasIndex(x => new { x.StockId, x.Date })
            .IsUnique();

        builder.HasIndex(x => x.Date);
    }
}
