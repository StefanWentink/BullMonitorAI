using BullMonitor.Data.Abstractions.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BullMonitor.Data.EF.Configurations;

internal class FinraShortInterestConfiguration : IEntityTypeConfiguration<FinraShortInterest>
{
    public void Configure(EntityTypeBuilder<FinraShortInterest> builder)
    {
        builder.ToTable("FinraShortInterest");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.DaysToCoverQuantity).HasPrecision(18, 4);
        builder.Property(x => x.ChangePercent).HasPrecision(18, 4);

        builder
            .Property(x => x.MarketClassCode)
            .HasMaxLength(10);

        // One record per stock per biweekly settlement date
        builder.Property(x => x.Date).HasColumnName("SettlementDate");

        builder
            .HasIndex(x => new { x.StockId, x.Date })
            .IsUnique()
            .HasDatabaseName("IX_FinraShortInterest_Unique_Per_Stock_Date");

        builder
            .HasOne(x => x.Stock)
            .WithMany(s => s.ShortInterests)
            .HasForeignKey(x => x.StockId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
