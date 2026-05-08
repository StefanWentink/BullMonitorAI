using BullMonitor.Data.Abstractions.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BullMonitor.Data.EF.Configurations;

internal class TipRanksDrugPipelineEntryConfiguration : IEntityTypeConfiguration<TipRanksDrugPipelineEntry>
{
    public void Configure(EntityTypeBuilder<TipRanksDrugPipelineEntry> builder)
    {
        builder.ToTable("TipRanksDrugPipelineEntries");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Name).HasMaxLength(300);
        builder.Property(x => x.Condition).HasMaxLength(300);
        builder.Property(x => x.Stage).HasMaxLength(50).IsRequired();
        builder.Property(x => x.Status).HasMaxLength(100);
        builder.Property(x => x.StudyName).HasMaxLength(500);

        builder
            .HasIndex(x => new { x.StockId, x.Name, x.Stage })
            .HasDatabaseName("IX_TipRanksDrugPipelineEntry_Unique_Per_Stock_Name_Stage");

        builder.HasIndex(x => x.StockId);

        builder
            .HasOne(x => x.Stock)
            .WithMany(s => s.DrugPipelineEntries)
            .HasForeignKey(x => x.StockId);
    }
}
