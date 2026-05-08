using BullMonitor.Data.Abstractions.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BullMonitor.Data.EF.Configurations;

internal class TipRanksConsensusSnapshotConfiguration : IEntityTypeConfiguration<TipRanksConsensusSnapshot>
{
    public void Configure(EntityTypeBuilder<TipRanksConsensusSnapshot> builder)
    {
        builder.ToTable("TipRanksConsensusSnapshots");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.ConsensusRating).HasMaxLength(30);

        builder
            .HasIndex(x => new { x.StockId, x.Date, x.IsTopAnalysts })
            .IsUnique()
            .HasDatabaseName("IX_TipRanksConsensusSnapshot_Unique_Per_Stock_Date_Series");

        builder.HasIndex(x => x.StockId);
    }
}
