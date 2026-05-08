using BullMonitor.Data.Abstractions.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BullMonitor.Data.EF.Configurations;

internal class StockConfiguration : IEntityTypeConfiguration<Stock>
{
    public void Configure(EntityTypeBuilder<Stock> builder)
    {
        builder.ToTable("Stocks");

        builder.HasKey(x => x.Id);

        builder
            .Property(x => x.Symbol)
            .IsRequired()
            .HasMaxLength(20);

        builder
            .Property(x => x.Name)
            .IsRequired()
            .HasMaxLength(500);

        builder
            .Property(x => x.Isin)
            .HasMaxLength(12);

        builder
            .Property(x => x.Description)
            .HasMaxLength(2000);

        builder
            .HasIndex(x => new { x.Symbol, x.StockMarketId })
            .IsUnique();

        builder.HasIndex(x => x.Isin);
        builder.HasIndex(x => x.CurrencyId);
        builder.HasIndex(x => x.IndustryId);

        // Relationships
        builder
            .HasOne(x => x.Currency)
            .WithMany(c => c.Stocks)
            .HasForeignKey(x => x.CurrencyId)
            .OnDelete(DeleteBehavior.Restrict);

        builder
            .HasMany(x => x.Prices)
            .WithOne(x => x.Stock)
            .HasForeignKey(x => x.StockId)
            .OnDelete(DeleteBehavior.Cascade);

        builder
            .HasMany(x => x.ZacksRatings)
            .WithOne(x => x.Stock)
            .HasForeignKey(x => x.StockId)
            .OnDelete(DeleteBehavior.Cascade);

        builder
            .HasMany(x => x.TipRanksRatings)
            .WithOne(x => x.Stock)
            .HasForeignKey(x => x.StockId)
            .OnDelete(DeleteBehavior.Cascade);

        builder
            .HasMany(x => x.FmpRatings)
            .WithOne(x => x.Stock)
            .HasForeignKey(x => x.StockId)
            .OnDelete(DeleteBehavior.Cascade);

        builder
            .HasMany(x => x.YahooRatings)
            .WithOne(x => x.Stock)
            .HasForeignKey(x => x.StockId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
