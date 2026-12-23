using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace SignalForge.Infrastructure.Persistence.Configurations;

internal sealed class FinraVolumeConfiguration : IEntityTypeConfiguration<FinraVolumeRecord>
{
    public void Configure(EntityTypeBuilder<FinraVolumeRecord> builder)
    {
        builder.ToTable("FinraVolumes");
        builder.HasKey(volume => volume.Id);
        builder.Property(volume => volume.Symbol).HasMaxLength(32).IsRequired();
        builder.Property(volume => volume.Market).HasMaxLength(64).IsRequired();
        builder.Property(volume => volume.ShortVolume).HasPrecision(28, 6);
        builder.Property(volume => volume.ShortExemptVolume).HasPrecision(28, 6);
        builder.Property(volume => volume.TotalVolume).HasPrecision(28, 6);
        builder.HasIndex(volume => new { volume.FileId, volume.Symbol });
        builder.HasOne(volume => volume.File).WithMany(file => file.Volumes)
            .HasForeignKey(volume => volume.FileId).OnDelete(DeleteBehavior.Cascade);
    }
}
