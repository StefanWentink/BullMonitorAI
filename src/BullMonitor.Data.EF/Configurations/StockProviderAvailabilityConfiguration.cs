using BullMonitor.Common.Enums;
using BullMonitor.Data.Abstractions.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BullMonitor.Data.EF.Configurations;

internal class StockProviderAvailabilityConfiguration : IEntityTypeConfiguration<StockProviderAvailability>
{
    public void Configure(EntityTypeBuilder<StockProviderAvailability> builder)
    {
        builder.ToTable("StockProviderAvailabilities");

        builder.HasKey(x => x.Id);

        builder
            .Property(x => x.Id)
            .ValueGeneratedOnAdd();

        builder
            .HasIndex(x => new { x.StockId, x.ProviderName })
            .IsUnique();

        builder
            .Property(x => x.ProviderName)
            .IsRequired()
            .HasMaxLength(100)
            .HasConversion<string>();

        builder
            .Property(x => x.LastSyncedAt)
            .IsRequired(false);

        builder
            .Property(x => x.IsKnown)
            .IsRequired()
            .HasDefaultValue(true);

        builder
            .HasOne(x => x.Stock)
            .WithMany(x => x.ProviderAvailabilities)
            .HasForeignKey(x => x.StockId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
