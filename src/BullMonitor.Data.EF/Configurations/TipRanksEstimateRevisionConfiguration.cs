using BullMonitor.Data.Abstractions.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BullMonitor.Data.EF.Configurations;

internal class TipRanksEstimateRevisionConfiguration : IEntityTypeConfiguration<TipRanksEstimateRevision>
{
    public void Configure(EntityTypeBuilder<TipRanksEstimateRevision> builder)
    {
        builder.ToTable("TipRanksEstimateRevisions");

        builder.HasKey(x => x.Id);

        builder
            .HasIndex(x => new { x.StockId, x.FiscalYear, x.FiscalQuarter, x.SnapshotDate })
            .IsUnique()
            .HasDatabaseName("IX_TipRanksEstimateRevision_Unique");

        builder.HasIndex(x => x.StockId);

        builder
            .HasOne(x => x.Stock)
            .WithMany()
            .HasForeignKey(x => x.StockId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
