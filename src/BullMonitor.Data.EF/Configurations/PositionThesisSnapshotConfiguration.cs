using BullMonitor.Data.Abstractions.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BullMonitor.Data.EF.Configurations;

internal class PositionThesisSnapshotConfiguration : IEntityTypeConfiguration<PositionThesisSnapshot>
{
    public void Configure(EntityTypeBuilder<PositionThesisSnapshot> builder)
    {
        builder.ToTable("PositionThesisSnapshots");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.EntryPrice).HasPrecision(18, 4);
        builder.Property(x => x.TopLeavesJson).HasColumnType("nvarchar(max)");
        builder.Property(x => x.FullBreakdownJson).HasColumnType("nvarchar(max)");

        builder.HasIndex(x => new { x.StockId, x.IsActive });
        builder.HasIndex(x => x.EntryDate);

        builder.HasOne(x => x.Stock)
            .WithMany()
            .HasForeignKey(x => x.StockId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
