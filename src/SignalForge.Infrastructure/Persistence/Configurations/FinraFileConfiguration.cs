using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace SignalForge.Infrastructure.Persistence.Configurations;

internal sealed class FinraFileConfiguration : IEntityTypeConfiguration<FinraFileRecord>
{
    public void Configure(EntityTypeBuilder<FinraFileRecord> builder)
    {
        builder.ToTable("FinraFiles");
        builder.HasKey(file => file.Id);
        builder.Property(file => file.Id).ValueGeneratedNever();
        builder.Property(file => file.TradeDate).HasColumnType("date");
        builder.HasIndex(file => file.TradeDate);
        builder.HasIndex(file => file.RetrievalId).IsUnique();
        builder.HasOne(file => file.Retrieval).WithMany().HasForeignKey(file => file.RetrievalId).OnDelete(DeleteBehavior.Restrict);
    }
}
