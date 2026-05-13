using BullMonitor.Data.Abstractions.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BullMonitor.Data.EF.Configurations;

internal class TipRanksKpiConfiguration : IEntityTypeConfiguration<TipRanksKpi>
{
    public void Configure(EntityTypeBuilder<TipRanksKpi> builder)
    {
        builder.ToTable("TipRanksKpis");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.KpiGroup).HasMaxLength(200).IsRequired();
        builder.Property(x => x.MetricName).HasMaxLength(200).IsRequired();
        builder.Property(x => x.DataType).HasMaxLength(50);
        builder.Property(x => x.Value).HasPrecision(24, 4);

        builder.HasIndex(x => new { x.StockId, x.KpiGroup, x.MetricName, x.Date })
            .IsUnique()
            .HasDatabaseName("IX_TipRanksKpis_StockId_Group_Metric_Date");
    }
}
