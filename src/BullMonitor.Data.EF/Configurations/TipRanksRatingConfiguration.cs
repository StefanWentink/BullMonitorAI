using BullMonitor.Data.Abstractions.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BullMonitor.Data.EF.Configurations;

public class TipRanksRatingConfiguration : IEntityTypeConfiguration<TipRanksRating>
{
    public void Configure(EntityTypeBuilder<TipRanksRating> builder)
    {
        builder.ToTable("TipRanksRatings");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.AnalystConsensusLabel).HasMaxLength(50);
        builder.Property(x => x.AiRating).HasMaxLength(50);
        builder.Property(x => x.TechnicalRating).HasMaxLength(50);
        builder.Property(x => x.NewsSentimentLabel).HasMaxLength(20);
        builder.Property(x => x.BloggerSignal).HasMaxLength(20);
        builder.Property(x => x.InvestorSentiment).HasMaxLength(20);

        builder.Property(x => x.AnalystPriceTarget).HasPrecision(18, 4);
        builder.Property(x => x.ShortInterestPercent).HasPrecision(8, 6);

        builder
            .HasIndex(x => new { x.StockId, x.RatingDate })
            .IsUnique()
            .HasDatabaseName("IX_TipRanksRating_Unique_Per_Stock_Date");

        builder.HasIndex(x => x.RatingDate);
        builder.HasIndex(x => x.SmartScore);
        builder.HasIndex(x => x.AiScore);
    }
}
