using BullMonitor.Data.Abstractions.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BullMonitor.Data.EF.Configurations;

internal class TipRanksQuarterlyRatioConfiguration : IEntityTypeConfiguration<TipRanksQuarterlyRatio>
{
    public void Configure(EntityTypeBuilder<TipRanksQuarterlyRatio> builder)
    {
        builder.ToTable("TipRanksQuarterlyRatios");

        builder.HasKey(x => x.Id);

        builder.HasIndex(x => new { x.StockId, x.FiscalYear, x.FiscalPeriod })
            .IsUnique()
            .HasDatabaseName("IX_TipRanksQuarterlyRatios_StockId_FY_FP");
    }
}
