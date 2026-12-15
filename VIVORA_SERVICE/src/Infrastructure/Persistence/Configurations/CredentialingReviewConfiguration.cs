using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Vivora.Domain.Identity;
using Vivora.Domain.Profiles;

namespace Vivora.Infrastructure.Persistence.Configurations;

/// <summary>
/// Mapeamento de credentialing_reviews (DER §1.8): histórico append-only das análises do
/// administrador. Os CHECKs nomeados (decisão restrita e motivo obrigatório na rejeição)
/// entram na migration como SQL explícito — o EF Core não expõe CHECK com nome via Fluent,
/// e os nomes do DER são contrato verificado pelos testes de integração — como no
/// credenciamento da HU-003.
/// </summary>
internal sealed class CredentialingReviewConfiguration : IEntityTypeConfiguration<CredentialingReview>
{
    public void Configure(EntityTypeBuilder<CredentialingReview> builder)
    {
        builder.ToTable("credentialing_reviews");

        builder.HasKey(r => r.Id);

        builder.Property(r => r.Id)
            .HasColumnName("id")
            .HasDefaultValueSql("gen_random_uuid()");

        builder.Property(r => r.ProfessionalId)
            .HasColumnName("professional_id")
            .IsRequired();

        builder.Property(r => r.ReviewerAdminId)
            .HasColumnName("reviewer_admin_id")
            .IsRequired();

        builder.Property(r => r.Decision)
            .HasColumnName("decision")
            .IsRequired();

        builder.Property(r => r.Reason)
            .HasColumnName("reason");

        builder.Property(r => r.DecidedAt)
            .HasColumnName("decided_at")
            .HasDefaultValueSql("now()");

        // Histórico do profissional do mais recente para o mais antigo (motivo vigente).
        builder.HasIndex(r => new { r.ProfessionalId, r.DecidedAt })
            .HasDatabaseName("ix_credentialing_reviews_professional")
            .IsDescending(false, true);

        builder.HasOne<Professional>()
            .WithMany()
            .HasForeignKey(r => r.ProfessionalId)
            .HasConstraintName("fk_credentialing_reviews_professionals")
            .OnDelete(DeleteBehavior.Restrict);

        // Declarativo (DER §1.8): só conta com âncora admins registra análise.
        builder.HasOne<Admin>()
            .WithMany()
            .HasForeignKey(r => r.ReviewerAdminId)
            .HasConstraintName("fk_credentialing_reviews_admins")
            .OnDelete(DeleteBehavior.Restrict);
    }
}
