using BullMonitor.Data.Abstractions.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BullMonitor.Data.EF.Configurations;

internal class TipRanksAnalystRatingConfiguration : IEntityTypeConfiguration<TipRanksAnalystRating>
{
    public void Configure(EntityTypeBuilder<TipRanksAnalystRating> builder)
    {
        builder.ToTable("TipRanksAnalystRatings");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.ExternalId).HasMaxLength(100);
        builder.Property(x => x.Date).HasColumnName("RatingDate");
        builder.Property(x => x.NewRating).HasMaxLength(10).IsRequired();
        builder.Property(x => x.Action).HasMaxLength(20);
        builder.Property(x => x.PriceTarget).HasPrecision(18, 4);
        builder.Property(x => x.PreviousPriceTarget).HasPrecision(18, 4);
        builder.Property(x => x.AnalystFirm).HasMaxLength(200);
        builder.Property(x => x.AnalystName).HasMaxLength(200);
        builder.Property(x => x.NewsUrl).HasMaxLength(500);
        builder.Property(x => x.NewsTitle).HasMaxLength(500);

        builder
            .HasIndex(x => x.ExternalId)
            .HasDatabaseName("IX_TipRanksAnalystRating_ExternalId");

        builder.HasIndex(x => new { x.StockId, x.Date });

        // Leaderboard query groups by (AnalystName, RatingDate) across all stocks.
        builder
            .HasIndex(x => new { x.AnalystName, x.Date })
            .HasDatabaseName("IX_TipRanksAnalystRating_AnalystName_RatingDate");
    }
}
