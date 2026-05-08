using BullMonitor.Data.Abstractions.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BullMonitor.Data.EF.Configurations;

internal class TipRanksDividendConfiguration : IEntityTypeConfiguration<TipRanksDividend>
{
    public void Configure(EntityTypeBuilder<TipRanksDividend> builder)
    {
        builder.ToTable("TipRanksDividends");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Amount).HasPrecision(18, 6);
        builder.Property(x => x.Frequency).HasMaxLength(20);
        builder.Property(x => x.Date).HasColumnName("ExDate");

        builder
            .HasIndex(x => new { x.StockId, x.Date })
            .IsUnique()
            .HasDatabaseName("IX_TipRanksDividend_Unique_Per_Stock_ExDate");

        builder.HasIndex(x => x.StockId);
    }
}
