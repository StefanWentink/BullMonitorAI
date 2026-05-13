using BullMonitor.Data.Abstractions.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BullMonitor.Data.EF.Configurations;

internal class TipRanksMediaCoverageConfiguration : IEntityTypeConfiguration<TipRanksMediaCoverage>
{
    public void Configure(EntityTypeBuilder<TipRanksMediaCoverage> builder)
    {
        builder.ToTable("TipRanksMediaCoverages");

        builder.HasKey(x => x.Id);

        builder.HasIndex(x => new { x.StockId, x.Date })
            .IsUnique()
            .HasDatabaseName("IX_TipRanksMediaCoverages_StockId_Date");
    }
}
