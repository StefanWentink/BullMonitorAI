using BullMonitor.Data.Abstractions.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BullMonitor.Data.EF.Configurations;

internal class TipRanksOptionsActivityConfiguration : IEntityTypeConfiguration<TipRanksOptionsActivity>
{
    public void Configure(EntityTypeBuilder<TipRanksOptionsActivity> builder)
    {
        builder.ToTable("TipRanksOptionsActivity");

        builder.HasKey(x => x.Id);

        builder
            .HasIndex(x => new { x.StockId, x.Date })
            .IsUnique()
            .HasDatabaseName("IX_TipRanksOptionsActivity_Unique_Per_Stock_Date");

        builder.HasIndex(x => x.StockId);
    }
}
