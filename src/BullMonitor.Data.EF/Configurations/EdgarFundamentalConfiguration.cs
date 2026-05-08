using BullMonitor.Data.Abstractions.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BullMonitor.Data.EF.Configurations;

internal class EdgarFundamentalConfiguration : IEntityTypeConfiguration<EdgarFundamental>
{
    public void Configure(EntityTypeBuilder<EdgarFundamental> builder)
    {
        builder.ToTable("EdgarFundamentals");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Cik).HasMaxLength(10).IsRequired();
        builder.Property(x => x.Concept).HasMaxLength(100).IsRequired();
        builder.Property(x => x.FiscalPeriod).HasMaxLength(4);
        builder.Property(x => x.Form).HasMaxLength(10).IsRequired();
        builder.Property(x => x.Value).HasPrecision(28, 4);

        // SyncDate is stored in the Date column
        builder.Property(x => x.Date).HasColumnName("SyncDate");

        // Unique per filing fact — prevents duplicate inserts from concurrent syncs
        builder
            .HasIndex(x => new { x.StockId, x.Concept, x.PeriodEnd, x.Form })
            .IsUnique()
            .HasDatabaseName("IX_EdgarFundamental_Unique_Per_Fact");

        builder.HasIndex(x => new { x.StockId, x.Concept, x.PeriodEnd });
        builder.HasIndex(x => x.Date);

        builder
            .HasOne(x => x.Stock)
            .WithMany(s => s.EdgarFundamentals)
            .HasForeignKey(x => x.StockId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
