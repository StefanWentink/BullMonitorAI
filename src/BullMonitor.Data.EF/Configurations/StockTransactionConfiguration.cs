using BullMonitor.Data.Abstractions.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BullMonitor.Data.EF.Configurations;

internal class StockTransactionConfiguration : IEntityTypeConfiguration<StockTransaction>
{
    public void Configure(EntityTypeBuilder<StockTransaction> builder)
    {
        builder.ToTable("StockTransactions");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Quantity)
            .HasPrecision(18, 6);

        builder.Property(x => x.PricePerShare)
            .HasPrecision(18, 4);

        builder.Property(x => x.UsdEurRate)
            .HasPrecision(18, 6);

        builder.Property(x => x.Note)
            .HasMaxLength(500);

        builder.HasIndex(x => new { x.StockId, x.TransactionDate })
            .HasDatabaseName("IX_StockTransaction_Stock_Date");

        builder.HasIndex(x => x.TransactionDate);
    }
}
