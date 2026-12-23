using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace SignalForge.Infrastructure.Persistence.Configurations;

internal sealed class DataSourceConfiguration : IEntityTypeConfiguration<DataSourceRecord>
{
    internal const string FinraDailyShortSaleVolumeKey = "finra-daily-short-sale-volume";

    public void Configure(EntityTypeBuilder<DataSourceRecord> builder)
    {
        builder.ToTable("DataSources");
        builder.HasKey(source => source.Key);
        builder.Property(source => source.Key).HasMaxLength(100);
        builder.Property(source => source.DisplayName).HasMaxLength(200).IsRequired();
        builder.Property(source => source.Notes).HasMaxLength(2000);
        builder.HasData(new DataSourceRecord
        {
            Key = FinraDailyShortSaleVolumeKey,
            DisplayName = "FINRA daily short sale volume"
        });
    }
}
