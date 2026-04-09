using BullMonitor.Data.Abstractions.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BullMonitor.Data.EF.Configurations;

internal sealed class MacroIndicatorConfiguration : IEntityTypeConfiguration<MacroIndicator>
{
    public void Configure(EntityTypeBuilder<MacroIndicator> builder)
    {
        builder.ToTable("MacroIndicators");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.SeriesId)
            .IsRequired()
            .HasMaxLength(20);

        builder.Property(x => x.Value)
            .HasPrecision(18, 6);

        builder.HasIndex(x => new { x.SeriesId, x.Date })
            .IsUnique()
            .HasDatabaseName("IX_MacroIndicator_SeriesId_Date");
    }
}
