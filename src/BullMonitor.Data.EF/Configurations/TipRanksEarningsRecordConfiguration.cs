using BullMonitor.Data.Abstractions.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BullMonitor.Data.EF.Configurations;

internal class TipRanksEarningsRecordConfiguration : IEntityTypeConfiguration<TipRanksEarningsRecord>
{
    public void Configure(EntityTypeBuilder<TipRanksEarningsRecord> builder)
    {
        builder.ToTable("TipRanksEarningsRecords");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.EpsSurprisePercent).HasPrecision(10, 6);
        builder.Property(x => x.RevenueSurprisePercent).HasPrecision(10, 6);
        builder.Property(x => x.Date).HasColumnName("ReportedDate");

        builder
            .HasIndex(x => new { x.StockId, x.FiscalYear, x.FiscalQuarter })
            .IsUnique()
            .HasDatabaseName("IX_TipRanksEarningsRecord_Unique_Per_Stock_FY_FQ");

        builder.HasIndex(x => x.StockId);
    }
}
