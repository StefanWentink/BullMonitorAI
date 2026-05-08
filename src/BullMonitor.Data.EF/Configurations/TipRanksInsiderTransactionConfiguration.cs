using BullMonitor.Data.Abstractions.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BullMonitor.Data.EF.Configurations;

internal class TipRanksInsiderTransactionConfiguration : IEntityTypeConfiguration<TipRanksInsiderTransaction>
{
    public void Configure(EntityTypeBuilder<TipRanksInsiderTransaction> builder)
    {
        builder.ToTable("TipRanksInsiderTransactions");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.ExternalId).HasMaxLength(100);
        builder.Property(x => x.Date).HasColumnName("TransactionDate");
        builder.Property(x => x.TransactionType).HasMaxLength(100).IsRequired();
        builder.Property(x => x.InsiderName).HasMaxLength(200);
        builder.Property(x => x.InsiderRole).HasMaxLength(100);

        builder
            .HasIndex(x => x.ExternalId)
            .HasDatabaseName("IX_TipRanksInsiderTransaction_ExternalId");

        builder.HasIndex(x => new { x.StockId, x.Date })
            .HasDatabaseName("IX_TipRanksInsiderTransactions_StockId_TransactionDate");
    }
}
