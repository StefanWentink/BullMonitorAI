using BullMonitor.Data.Abstractions.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BullMonitor.Data.EF.Configurations;

internal class FinraThresholdListConfiguration : IEntityTypeConfiguration<FinraThresholdList>
{
    public void Configure(EntityTypeBuilder<FinraThresholdList> builder)
    {
        builder.ToTable("FinraThresholdList");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.ThresholdListFlag).HasMaxLength(4);
        builder.Property(x => x.RegShoThresholdFlag).HasMaxLength(4);
        builder.Property(x => x.Rule4320Flag).HasMaxLength(4);
        builder.Property(x => x.MarketClassCode).HasMaxLength(10);
        builder.Property(x => x.Date).HasColumnName("TradeDate");

        // One record per stock per daily trade date
        builder
            .HasIndex(x => new { x.StockId, x.Date })
            .IsUnique()
            .HasDatabaseName("IX_FinraThresholdList_Unique_Per_Stock_Date");

        builder
            .HasOne(x => x.Stock)
            .WithMany(s => s.ThresholdListEntries)
            .HasForeignKey(x => x.StockId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
