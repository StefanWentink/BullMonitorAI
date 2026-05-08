using BullMonitor.Data.Abstractions.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BullMonitor.Data.EF.Configurations;

internal class TipRanksHedgeFundActivityConfiguration : IEntityTypeConfiguration<TipRanksHedgeFundActivity>
{
    public void Configure(EntityTypeBuilder<TipRanksHedgeFundActivity> builder)
    {
        builder.ToTable("TipRanksHedgeFundActivity");

        builder.HasKey(x => x.Id);

        builder
            .HasIndex(x => new { x.StockId, x.Date })
            .IsUnique()
            .HasDatabaseName("IX_TipRanksHedgeFundActivity_Unique_Per_Stock_Date");

        builder.HasIndex(x => x.StockId);
    }
}
