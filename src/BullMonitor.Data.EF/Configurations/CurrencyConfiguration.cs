using BullMonitor.Data.Abstractions.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BullMonitor.Data.EF.Configurations;

internal sealed class CurrencyConfiguration : IEntityTypeConfiguration<Currency>
{
    public void Configure(EntityTypeBuilder<Currency> builder)
    {
        builder.ToTable("Currencies");

        builder.HasKey(c => c.Id);

        builder
            .Property(c => c.Code)
            .IsRequired()
            .HasMaxLength(3);

        builder
            .HasIndex(c => c.Code)
            .IsUnique();

        builder
            .Property(c => c.Name)
            .IsRequired()
            .HasMaxLength(100);

        builder
            .Property(c => c.Symbol)
            .IsRequired()
            .HasMaxLength(10);

        builder
            .Property(c => c.DecimalPlaces)
            .IsRequired();

        builder
            .Property(c => c.IsActive)
            .IsRequired();

        builder
            .Property(c => c.CreatedAt)
            .IsRequired();

        // Relationships
        builder
            .HasMany(c => c.StockMarkets)
            .WithOne(sm => sm.DefaultCurrency)
            .HasForeignKey(sm => sm.DefaultCurrencyId)
            .OnDelete(DeleteBehavior.Restrict);

        builder
            .HasMany(c => c.Stocks)
            .WithOne(s => s.Currency)
            .HasForeignKey(s => s.CurrencyId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
