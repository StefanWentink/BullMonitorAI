using BullMonitor.Data.Abstractions.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BullMonitor.Data.EF.Configurations;

internal sealed class ExchangeRateHistoryConfiguration : IEntityTypeConfiguration<ExchangeRateHistory>
{
    public void Configure(EntityTypeBuilder<ExchangeRateHistory> builder)
    {
        builder.ToTable("ExchangeRateHistory");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.UsdToEur).HasPrecision(18, 6);
        builder.Property(x => x.EurToUsd).HasPrecision(18, 6);
        builder.HasIndex(x => x.Date).IsUnique().HasDatabaseName("IX_ExchangeRateHistory_Date");
    }
}
