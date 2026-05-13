using BullMonitor.Data.Abstractions.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BullMonitor.Data.EF.Configurations;

internal class TipRanksBloggerPostConfiguration : IEntityTypeConfiguration<TipRanksBloggerPost>
{
    public void Configure(EntityTypeBuilder<TipRanksBloggerPost> builder)
    {
        builder.ToTable("TipRanksBloggerPosts");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.ExternalId).HasMaxLength(100);
        builder.Property(x => x.Position).HasMaxLength(20).IsRequired();
        builder.Property(x => x.Action).HasMaxLength(50);
        builder.Property(x => x.BloggerName).HasMaxLength(200);
        builder.Property(x => x.BloggerFirm).HasMaxLength(200);
        builder.Property(x => x.ArticleUrl).HasMaxLength(1000);
        builder.Property(x => x.ArticleSite).HasMaxLength(100);

        builder.HasIndex(x => x.ExternalId)
            .HasDatabaseName("IX_TipRanksBloggerPosts_ExternalId");

        builder.HasIndex(x => new { x.StockId, x.Date })
            .HasDatabaseName("IX_TipRanksBloggerPosts_StockId_Date");
    }
}
