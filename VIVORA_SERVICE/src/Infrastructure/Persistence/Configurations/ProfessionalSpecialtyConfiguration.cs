using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Vivora.Domain.Catalog;
using Vivora.Domain.Identity;
using Vivora.Domain.Profiles;

namespace Vivora.Infrastructure.Persistence.Configurations;

/// <summary>
/// Mapeamento de professional_specialties (DER §1.5): PK composta (professional_id,
/// specialty_id) cobre o caminho "profissional → especialidades"; o índice inverso único
/// ux_professional_specialties_specialty cobre o caminho da busca (HU-006). FKs RESTRICT —
/// nenhuma especialidade sai do catálogo por DELETE e nenhum profissional é excluído em cascata.
/// </summary>
internal sealed class ProfessionalSpecialtyConfiguration : IEntityTypeConfiguration<ProfessionalSpecialty>
{
    public void Configure(EntityTypeBuilder<ProfessionalSpecialty> builder)
    {
        builder.ToTable("professional_specialties");

        builder.HasKey(ps => new { ps.ProfessionalId, ps.SpecialtyId });

        builder.Property(ps => ps.ProfessionalId)
            .HasColumnName("professional_id")
            .ValueGeneratedNever();

        builder.Property(ps => ps.SpecialtyId)
            .HasColumnName("specialty_id")
            .ValueGeneratedNever();

        // Caminho inverso da busca (HU-006): especialidade → profissionais.
        builder.HasIndex(ps => new { ps.SpecialtyId, ps.ProfessionalId })
            .HasDatabaseName("ux_professional_specialties_specialty")
            .IsUnique();

        builder.HasOne<Professional>()
            .WithMany()
            .HasForeignKey(ps => ps.ProfessionalId)
            .HasConstraintName("fk_professional_specialties_professionals")
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<Specialty>()
            .WithMany()
            .HasForeignKey(ps => ps.SpecialtyId)
            .HasConstraintName("fk_professional_specialties_specialties")
            .OnDelete(DeleteBehavior.Restrict);
    }
}
