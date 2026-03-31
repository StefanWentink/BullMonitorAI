using BullMonitor.Data.Abstractions.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BullMonitor.Data.EF.Configurations;

public class StockRatingConfiguration : IEntityTypeConfiguration<StockRating>
{
    public void Configure(EntityTypeBuilder<StockRating> builder)
    {
        builder.ToTable("StockRatings");

        builder.HasKey(x => x.Id);

        builder
            .Property(x => x.Rating)
            .IsRequired()
            .HasMaxLength(50);

        builder
            .Property(x => x.NumericScore)
            .HasPrecision(18, 4);

        builder
            .Property(x => x.Score)
            .HasPrecision(18, 4);

        builder
            .Property(x => x.TargetPrice)
            .HasPrecision(18, 4);

        builder
            .Property(x => x.Recommendation)
            .HasMaxLength(500);

        builder
            .HasIndex(x => new { x.StockId, x.RatingSourceId, x.RatingDate })
            .IsUnique()
            .HasDatabaseName("IX_StockRating_Unique_Per_Stock_Source_Date");

        builder.HasIndex(x => x.RatingDate);
    }
}
