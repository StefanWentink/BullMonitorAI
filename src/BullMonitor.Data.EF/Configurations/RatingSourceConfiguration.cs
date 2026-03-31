using BullMonitor.Data.Abstractions.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BullMonitor.Data.EF.Configurations;

public class RatingSourceConfiguration : IEntityTypeConfiguration<RatingSource>
{
    public void Configure(EntityTypeBuilder<RatingSource> builder)
    {
        builder.ToTable("RatingSources");
        
        builder.HasKey(x => x.Id);
        
        builder
            .Property(x => x.Code)
            .IsRequired()
            .HasMaxLength(50);

        builder
            .Property(x => x.Name)
            .IsRequired()
            .HasMaxLength(200);

        builder
            .Property(x => x.Website)
            .HasMaxLength(500);

        builder
            .Property(x => x.Description)
            .HasMaxLength(1000);

        builder
            .HasIndex(x => x.Code)
            .IsUnique();

        builder
            .HasMany(x => x.Ratings)
            .WithOne(x => x.RatingSource)
            .HasForeignKey(x => x.RatingSourceId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
