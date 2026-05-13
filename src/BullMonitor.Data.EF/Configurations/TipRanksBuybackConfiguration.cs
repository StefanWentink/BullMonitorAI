using BullMonitor.Data.Abstractions.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BullMonitor.Data.EF.Configurations;

internal class TipRanksBuybackConfiguration : IEntityTypeConfiguration<TipRanksBuyback>
{
    public void Configure(EntityTypeBuilder<TipRanksBuyback> builder)
    {
        builder.ToTable("TipRanksBuybacks");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Value).HasPrecision(24, 4);

        builder.HasIndex(x => new { x.StockId, x.Date })
            .IsUnique()
            .HasDatabaseName("IX_TipRanksBuybacks_StockId_Date");
    }
}
