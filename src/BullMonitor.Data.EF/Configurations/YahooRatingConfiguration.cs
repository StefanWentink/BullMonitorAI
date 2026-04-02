using BullMonitor.Data.Abstractions.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BullMonitor.Data.EF.Configurations;

public class YahooRatingConfiguration : IEntityTypeConfiguration<YahooRating>
{
    public void Configure(EntityTypeBuilder<YahooRating> builder)
    {
        builder.ToTable("YahooRatings");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.ConsensusRating).HasMaxLength(50);
        builder.Property(x => x.AveragePriceTarget).HasPrecision(18, 4);
        builder.Property(x => x.HighPriceTarget).HasPrecision(18, 4);
        builder.Property(x => x.LowPriceTarget).HasPrecision(18, 4);
        builder.Property(x => x.LatestClose).HasPrecision(18, 4);

        builder
            .HasIndex(x => new { x.StockId, x.RatingDate })
            .IsUnique()
            .HasDatabaseName("IX_YahooRating_Unique_Per_Stock_Date");

        builder.HasIndex(x => x.RatingDate);
    }
}
