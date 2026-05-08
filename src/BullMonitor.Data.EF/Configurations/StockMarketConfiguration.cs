using BullMonitor.Data.Abstractions.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BullMonitor.Data.EF.Configurations;

internal class StockMarketConfiguration : IEntityTypeConfiguration<StockMarket>
{
    public void Configure(EntityTypeBuilder<StockMarket> builder)
    {
        builder.ToTable("StockMarkets");

        builder.HasKey(x => x.Id);

        builder
            .Property(x => x.Code)
            .IsRequired()
            .HasMaxLength(20);

        builder
            .Property(x => x.Name)
            .IsRequired()
            .HasMaxLength(200);

        builder
            .Property(x => x.Country)
            .IsRequired()
            .HasMaxLength(100);

        builder
            .Property(x => x.TimeZone)
            .IsRequired()
            .HasMaxLength(100);

        builder
            .Property(x => x.Description)
            .HasMaxLength(1000);

        builder
            .HasIndex(x => x.Code)
            .IsUnique();

        builder.HasIndex(x => x.DefaultCurrencyId);

        // Relationships
        builder
            .HasOne(x => x.DefaultCurrency)
            .WithMany(c => c.StockMarkets)
            .HasForeignKey(x => x.DefaultCurrencyId)
            .OnDelete(DeleteBehavior.Restrict);

        builder
            .HasMany(x => x.Stocks)
            .WithOne(x => x.StockMarket)
            .HasForeignKey(x => x.StockMarketId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
