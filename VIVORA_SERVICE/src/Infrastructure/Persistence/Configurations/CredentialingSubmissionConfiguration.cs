using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Vivora.Domain.Identity;
using Vivora.Domain.Profiles;

namespace Vivora.Infrastructure.Persistence.Configurations;

/// <summary>
/// Mapeamento de credentialing_submissions (DER §1.7): histórico append-only de envios.
/// Um envio por instante — ux_credentialing_submissions_once (professional_id, submitted_at) —
/// e leitura por profissional em ordem recente via ix_credentialing_submissions_professional.
/// </summary>
internal sealed class CredentialingSubmissionConfiguration : IEntityTypeConfiguration<CredentialingSubmission>
{
    public void Configure(EntityTypeBuilder<CredentialingSubmission> builder)
    {
        builder.ToTable("credentialing_submissions");

        builder.HasKey(s => s.Id);

        builder.Property(s => s.Id)
            .HasColumnName("id")
            .HasDefaultValueSql("gen_random_uuid()");

        builder.Property(s => s.ProfessionalId)
            .HasColumnName("professional_id")
            .IsRequired();

        builder.Property(s => s.SubmittedAt)
            .HasColumnName("submitted_at")
            .IsRequired();

        // Histórico do profissional do mais recente para o mais antigo (HU-005).
        builder.HasIndex(s => new { s.ProfessionalId, s.SubmittedAt })
            .HasDatabaseName("ix_credentialing_submissions_professional")
            .IsDescending(false, true);

        // Um envio por ato: o mesmo instante duas vezes para o mesmo profissional é duplicidade.
        builder.HasIndex(s => new { s.ProfessionalId, s.SubmittedAt })
            .HasDatabaseName("ux_credentialing_submissions_once")
            .IsUnique();

        builder.HasOne<Professional>()
            .WithMany()
            .HasForeignKey(s => s.ProfessionalId)
            .HasConstraintName("fk_credentialing_submissions_professionals")
            .OnDelete(DeleteBehavior.Restrict);
    }
}
