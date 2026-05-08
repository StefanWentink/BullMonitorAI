using BullMonitor.Data.Abstractions.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BullMonitor.Data.EF.Configurations;

internal class FmpRatingConfiguration : IEntityTypeConfiguration<FmpRating>
{
    public void Configure(EntityTypeBuilder<FmpRating> builder)
    {
        builder.ToTable("FmpRatings");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.ConsensusRating).HasMaxLength(50);
        builder.Property(x => x.AveragePriceTarget).HasPrecision(18, 4);
        builder.Property(x => x.HighPriceTarget).HasPrecision(18, 4);
        builder.Property(x => x.LowPriceTarget).HasPrecision(18, 4);
        builder.Property(x => x.LatestClose).HasPrecision(18, 4);
        builder.Property(x => x.Date).HasColumnName("RatingDate");

        builder
            .HasIndex(x => new { x.StockId, x.Date })
            .IsUnique()
            .HasDatabaseName("IX_FmpRating_Unique_Per_Stock_Date");

        builder.HasIndex(x => x.Date);
    }
}
