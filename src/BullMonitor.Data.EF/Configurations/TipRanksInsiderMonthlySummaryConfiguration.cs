using BullMonitor.Data.Abstractions.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BullMonitor.Data.EF.Configurations;

internal class TipRanksInsiderMonthlySummaryConfiguration : IEntityTypeConfiguration<TipRanksInsiderMonthlySummary>
{
    public void Configure(EntityTypeBuilder<TipRanksInsiderMonthlySummary> builder)
    {
        builder.ToTable("TipRanksInsiderMonthlySummaries");

        builder.HasKey(x => x.Id);

        builder.HasIndex(x => new { x.StockId, x.Date })
            .IsUnique()
            .HasDatabaseName("IX_TipRanksInsiderMonthlySummaries_StockId_Date");
    }
}
