using BullMonitor.Data.Abstractions.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BullMonitor.Data.EF.Configurations;

internal class TipRanksRatingConfiguration : IEntityTypeConfiguration<TipRanksRating>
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

        // Extended fundamentals
        builder.Property(x => x.PriceFreeCashFlowRatio).HasColumnType("float");
        builder.Property(x => x.Beta).HasColumnType("float");
        builder.Property(x => x.EpsGrowth).HasColumnType("float");
        builder.Property(x => x.EpsTtm).HasColumnType("float");
        builder.Property(x => x.YieldForward).HasColumnType("float");
        builder.Property(x => x.PayoutRatio).HasColumnType("float");
        builder.Property(x => x.EnterpriseValue).HasColumnType("bigint");

        // Extended technical indicators
        builder.Property(x => x.TechnicalRsi14).HasColumnType("float");
        builder.Property(x => x.TechnicalMacdLine).HasColumnType("float");
        builder.Property(x => x.TechnicalMacdSignal).HasColumnType("float");
        builder.Property(x => x.TechnicalBollingerUpper).HasColumnType("float");
        builder.Property(x => x.TechnicalBollingerLower).HasColumnType("float");

        // Extended statistics
        builder.Property(x => x.StatNetMargin).HasColumnType("float");
        builder.Property(x => x.StatGrossMargin).HasColumnType("float");
        builder.Property(x => x.StatOperatingMargin).HasColumnType("float");
        builder.Property(x => x.StatDebtToEquity).HasColumnType("float");
        builder.Property(x => x.StatCurrentRatio).HasColumnType("float");
        builder.Property(x => x.StatReturnOnAssets).HasColumnType("float");

        builder.Property(x => x.Date).HasColumnName("RatingDate");

        builder.Property(x => x.LastCheckedOn).IsRequired(false);

        builder
            .HasIndex(x => new { x.StockId, x.Date })
            .IsUnique()
            .HasDatabaseName("IX_TipRanksRating_Unique_Per_Stock_Date");

        builder.HasIndex(x => x.Date);
        builder.HasIndex(x => x.LastCheckedOn);
        builder.HasIndex(x => x.SmartScore);
        builder.HasIndex(x => x.AiScore);
    }
}
