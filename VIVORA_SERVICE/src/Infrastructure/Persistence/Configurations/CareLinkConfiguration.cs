using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Vivora.Domain.Identity;
using Vivora.Domain.Scheduling;

namespace Vivora.Infrastructure.Persistence.Configurations;

/// <summary>
/// Mapeamento de care_links (DER §2.5): o vínculo de atendimento paciente–profissional que nasce
/// no primeiro agendamento (HU-008 AC6) e sustenta a permissão do prontuário (HU-013). É
/// permanente por construção — sem status, sem <c>updated_at</c>, sem exclusão. O par é único
/// (<c>ux_care_links_pair</c>) e o índice inverso serve à lista de pacientes do profissional.
/// </summary>
internal sealed class CareLinkConfiguration : IEntityTypeConfiguration<CareLink>
{
    public void Configure(EntityTypeBuilder<CareLink> builder)
    {
        builder.ToTable("care_links");

        builder.HasKey(c => c.Id);

        builder.Property(c => c.Id)
            .HasColumnName("id")
            .HasDefaultValueSql("gen_random_uuid()");

        builder.Property(c => c.PatientId)
            .HasColumnName("patient_id")
            .IsRequired();

        builder.Property(c => c.ProfessionalId)
            .HasColumnName("professional_id")
            .IsRequired();

        builder.Property(c => c.CreatedAt)
            .HasColumnName("created_at")
            .HasDefaultValueSql("now()");

        builder.HasIndex(c => new { c.PatientId, c.ProfessionalId })
            .IsUnique()
            .HasDatabaseName("ux_care_links_pair");

        builder.HasIndex(c => new { c.ProfessionalId, c.PatientId })
            .HasDatabaseName("ix_care_links_professional");

        builder.HasOne<Patient>()
            .WithMany()
            .HasForeignKey(c => c.PatientId)
            .HasConstraintName("fk_care_links_patients")
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<Professional>()
            .WithMany()
            .HasForeignKey(c => c.ProfessionalId)
            .HasConstraintName("fk_care_links_professionals")
            .OnDelete(DeleteBehavior.Restrict);
    }
}
