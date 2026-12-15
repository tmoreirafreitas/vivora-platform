using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Vivora.Domain.Identity;
using Vivora.Domain.Profiles;

namespace Vivora.Infrastructure.Persistence.Configurations;

/// <summary>
/// Mapeamento de professional_credentialing (DER §1.4): a PK é a FK — um credenciamento por
/// profissional. Os CHECKs nomeados (ck_professional_credentialing_council_not_blank cobrindo
/// nome E registro, e ck_professional_credentialing_status) entram na migration como SQL
/// explícito — o EF Core não expõe CHECK com nome via Fluent, e os nomes do DER são contrato
/// verificado pelos testes de integração. NÃO há UNIQUE (conselho, registro) nesta HU — decisão
/// do usuário (2026-12-10); a pendência P2 do DER segue aberta.
/// </summary>
internal sealed class ProfessionalCredentialingConfiguration : IEntityTypeConfiguration<ProfessionalCredentialing>
{
    public void Configure(EntityTypeBuilder<ProfessionalCredentialing> builder)
    {
        builder.ToTable("professional_credentialing");

        builder.HasKey(c => c.ProfessionalId);

        builder.Property(c => c.ProfessionalId)
            .HasColumnName("professional_id")
            // O id é o do profissional correspondente — o credenciamento não gera id próprio.
            .ValueGeneratedNever();

        builder.Property(c => c.CouncilName)
            .HasColumnName("council_name")
            .IsRequired();

        builder.Property(c => c.CouncilRegistration)
            .HasColumnName("council_registration")
            .IsRequired();

        builder.Property(c => c.Status)
            .HasColumnName("credentialing_status")
            .IsRequired()
            .HasDefaultValue(CredentialingStatus.Pending);

        builder.Property(c => c.SubmittedAt)
            .HasColumnName("submitted_at")
            .HasDefaultValueSql("now()");

        builder.Property(c => c.CreatedAt)
            .HasColumnName("created_at")
            .HasDefaultValueSql("now()");

        builder.Property(c => c.UpdatedAt)
            .HasColumnName("updated_at")
            .HasDefaultValueSql("now()");

        // Busca pública (HU-006, DER §Vistas): índice parcial dos aprovados — a consulta
        // de quem aparece na busca filtra por este predicado sobre a PK.
        builder.HasIndex(c => c.ProfessionalId)
            .HasDatabaseName("ix_professional_credentialing_approved")
            .HasFilter("credentialing_status = 'approved'");

        // 1:1 sem navegação dos dois lados (DER §1.4); RESTRICT como toda FK do produto.
        builder.HasOne<Professional>()
            .WithOne()
            .HasForeignKey<ProfessionalCredentialing>(c => c.ProfessionalId)
            .HasConstraintName("fk_professional_credentialing_professionals")
            .OnDelete(DeleteBehavior.Restrict);
    }
}
