using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace SignalForge.Infrastructure.Persistence.Configurations;

internal sealed class IssuerConfiguration : IEntityTypeConfiguration<IssuerRecord>
{
    public void Configure(EntityTypeBuilder<IssuerRecord> builder)
    {
        builder.ToTable("Issuers");
        builder.HasKey(issuer => issuer.Id);
        builder.Property(issuer => issuer.Id).ValueGeneratedNever();
        builder.Property(issuer => issuer.DisplayName).HasMaxLength(300).IsRequired();
    }
}

internal sealed class SecurityConfiguration : IEntityTypeConfiguration<SecurityRecord>
{
    public void Configure(EntityTypeBuilder<SecurityRecord> builder)
    {
        builder.ToTable("Securities");
        builder.HasKey(security => security.Id);
        builder.Property(security => security.Id).ValueGeneratedNever();
        builder.Property(security => security.SecurityType).HasMaxLength(100).IsRequired();
    }
}

internal sealed class SecurityIssuerEvidenceConfiguration : IEntityTypeConfiguration<SecurityIssuerEvidenceRecord>
{
    public void Configure(EntityTypeBuilder<SecurityIssuerEvidenceRecord> builder)
    {
        builder.ToTable("SecurityIssuerEvidence", table => table.HasCheckConstraint("CK_SecurityIssuerEvidence_Dates", "[EffectiveFrom] IS NULL OR [EffectiveThrough] IS NULL OR [EffectiveFrom] <= [EffectiveThrough]"));
        builder.HasKey(evidence => evidence.Id);
        builder.Property(evidence => evidence.Id).ValueGeneratedNever();
        builder.Property(evidence => evidence.SourceKey).HasMaxLength(100).IsRequired();
        builder.Property(evidence => evidence.ReviewStatus).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.HasOne(evidence => evidence.Security).WithMany().HasForeignKey(evidence => evidence.SecurityId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(evidence => evidence.Issuer).WithMany().HasForeignKey(evidence => evidence.IssuerId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(evidence => evidence.Source).WithMany().HasForeignKey(evidence => evidence.SourceKey).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(evidence => new { evidence.SecurityId, evidence.EffectiveFrom, evidence.EffectiveThrough });
    }
}

internal sealed class SecurityListingEvidenceConfiguration : IEntityTypeConfiguration<SecurityListingEvidenceRecord>
{
    public void Configure(EntityTypeBuilder<SecurityListingEvidenceRecord> builder)
    {
        builder.ToTable("SecurityListingEvidence", table => table.HasCheckConstraint("CK_SecurityListingEvidence_Dates", "[EffectiveFrom] IS NULL OR [EffectiveThrough] IS NULL OR [EffectiveFrom] <= [EffectiveThrough]"));
        builder.HasKey(evidence => evidence.Id);
        builder.Property(evidence => evidence.Id).ValueGeneratedNever();
        builder.Property(evidence => evidence.Exchange).HasMaxLength(32).UseCollation("Latin1_General_100_BIN2").IsRequired();
        builder.Property(evidence => evidence.Ticker).HasMaxLength(100).UseCollation("Latin1_General_100_BIN2").IsRequired();
        builder.Property(evidence => evidence.SourceKey).HasMaxLength(100).IsRequired();
        builder.Property(evidence => evidence.ReviewStatus).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.HasOne(evidence => evidence.Security).WithMany().HasForeignKey(evidence => evidence.SecurityId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(evidence => evidence.Source).WithMany().HasForeignKey(evidence => evidence.SourceKey).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(evidence => new { evidence.Exchange, evidence.Ticker, evidence.EffectiveFrom, evidence.EffectiveThrough });
    }
}

internal sealed class ReferenceIdentifierEvidenceConfiguration : IEntityTypeConfiguration<ReferenceIdentifierEvidenceRecord>
{
    public void Configure(EntityTypeBuilder<ReferenceIdentifierEvidenceRecord> builder)
    {
        builder.ToTable("ReferenceIdentifierEvidence", table =>
        {
            table.HasCheckConstraint("CK_ReferenceIdentifierEvidence_Dates", "[EffectiveFrom] IS NULL OR [EffectiveThrough] IS NULL OR [EffectiveFrom] <= [EffectiveThrough]");
            table.HasCheckConstraint("CK_ReferenceIdentifierEvidence_Target", "([IssuerId] IS NULL AND [SecurityId] IS NOT NULL) OR ([IssuerId] IS NOT NULL AND [SecurityId] IS NULL)");
        });
        builder.HasKey(evidence => evidence.Id);
        builder.Property(evidence => evidence.Id).ValueGeneratedNever();
        builder.Property(evidence => evidence.IdentifierType).HasMaxLength(100).UseCollation("Latin1_General_100_BIN2").IsRequired();
        builder.Property(evidence => evidence.Value).HasMaxLength(200).UseCollation("Latin1_General_100_BIN2").IsRequired();
        builder.Property(evidence => evidence.SourceKey).HasMaxLength(100).IsRequired();
        builder.Property(evidence => evidence.ReviewStatus).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.HasOne(evidence => evidence.Issuer).WithMany().HasForeignKey(evidence => evidence.IssuerId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(evidence => evidence.Security).WithMany().HasForeignKey(evidence => evidence.SecurityId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(evidence => evidence.Source).WithMany().HasForeignKey(evidence => evidence.SourceKey).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(evidence => new { evidence.IdentifierType, evidence.Value, evidence.EffectiveFrom, evidence.EffectiveThrough });
    }
}

internal sealed class ClassificationSchemeConfiguration : IEntityTypeConfiguration<ClassificationSchemeRecord>
{
    public void Configure(EntityTypeBuilder<ClassificationSchemeRecord> builder)
    {
        builder.ToTable("ClassificationSchemes");
        builder.HasKey(scheme => scheme.Id);
        builder.Property(scheme => scheme.Id).ValueGeneratedNever();
        builder.Property(scheme => scheme.Name).HasMaxLength(200).IsRequired();
        builder.Property(scheme => scheme.Version).HasMaxLength(100).IsRequired();
        builder.Property(scheme => scheme.SourceKey).HasMaxLength(100).IsRequired();
        builder.HasOne(scheme => scheme.Source).WithMany().HasForeignKey(scheme => scheme.SourceKey).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(scheme => new { scheme.SourceKey, scheme.Name, scheme.Version }).IsUnique();
    }
}

internal sealed class ClassificationNodeConfiguration : IEntityTypeConfiguration<ClassificationNodeRecord>
{
    public void Configure(EntityTypeBuilder<ClassificationNodeRecord> builder)
    {
        builder.ToTable("ClassificationNodes");
        builder.HasKey(node => node.Id);
        builder.HasAlternateKey(node => new { node.SchemeId, node.Id });
        builder.Property(node => node.Id).ValueGeneratedNever();
        builder.Property(node => node.Code).HasMaxLength(100).UseCollation("Latin1_General_100_BIN2").IsRequired();
        builder.Property(node => node.Name).HasMaxLength(300).IsRequired();
        builder.HasOne(node => node.Scheme).WithMany().HasForeignKey(node => node.SchemeId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(node => node.Parent).WithMany().HasForeignKey(node => new { node.SchemeId, node.ParentId })
            .HasPrincipalKey(node => new { node.SchemeId, node.Id }).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(node => new { node.SchemeId, node.Code }).IsUnique();
    }
}

internal sealed class IssuerClassificationEvidenceConfiguration : IEntityTypeConfiguration<IssuerClassificationEvidenceRecord>
{
    public void Configure(EntityTypeBuilder<IssuerClassificationEvidenceRecord> builder)
    {
        builder.ToTable("IssuerClassificationEvidence", table => table.HasCheckConstraint("CK_IssuerClassificationEvidence_Dates", "[EffectiveFrom] IS NULL OR [EffectiveThrough] IS NULL OR [EffectiveFrom] <= [EffectiveThrough]"));
        builder.HasKey(evidence => evidence.Id);
        builder.Property(evidence => evidence.Id).ValueGeneratedNever();
        builder.Property(evidence => evidence.SourceKey).HasMaxLength(100).IsRequired();
        builder.Property(evidence => evidence.ReviewStatus).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.HasOne(evidence => evidence.Issuer).WithMany().HasForeignKey(evidence => evidence.IssuerId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(evidence => evidence.ClassificationNode).WithMany().HasForeignKey(evidence => evidence.ClassificationNodeId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(evidence => evidence.Source).WithMany().HasForeignKey(evidence => evidence.SourceKey).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(evidence => new { evidence.IssuerId, evidence.EffectiveFrom, evidence.EffectiveThrough });
    }
}
