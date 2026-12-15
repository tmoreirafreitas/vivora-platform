using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Vivora.Domain.Clinical;
using Vivora.Domain.Identity;
using Vivora.Domain.Scheduling;

namespace Vivora.Infrastructure.Persistence.Configurations;

/// <summary>
/// Mapeamento de exam_requests (DER §3.2 — HU-014): pedido de exames do paciente com autor
/// identificado, índice do prontuário por paciente e consulta de origem opcional — o
/// atendimento realizado ao qual o profissional vinculou o pedido (HU-015 AC4), nulo no
/// pedido avulso. O CHECK nomeado ck_exam_requests_exams_not_blank entra na migration.
/// </summary>
internal sealed class ExamRequestConfiguration : IEntityTypeConfiguration<ExamRequest>
{
    public void Configure(EntityTypeBuilder<ExamRequest> builder)
    {
        builder.ToTable("exam_requests");

        builder.HasKey(e => e.Id);

        builder.Property(e => e.Id)
            .HasColumnName("id")
            .HasDefaultValueSql("gen_random_uuid()");

        builder.Property(e => e.PatientId)
            .HasColumnName("patient_id")
            .IsRequired();

        builder.Property(e => e.ProfessionalId)
            .HasColumnName("professional_id")
            .IsRequired();

        builder.Property(e => e.AppointmentId)
            .HasColumnName("appointment_id");

        builder.Property(e => e.ExamsText)
            .HasColumnName("exams_text")
            .IsRequired(); // text sem limite no banco; o teto da HU-014 é regra de aplicação/validação.

        builder.Property(e => e.InstructionsText)
            .HasColumnName("instructions_text");

        builder.Property(e => e.CreatedAt)
            .HasColumnName("created_at")
            .HasDefaultValueSql("now()");

        builder.Property(e => e.UpdatedAt)
            .HasColumnName("updated_at")
            .HasDefaultValueSql("now()");

        // Prontuário do paciente em ordem cronológica (HU-014 AC4) e autoria (AC1).
        builder.HasIndex(e => new { e.PatientId, e.CreatedAt, e.Id })
            .HasDatabaseName("ix_exam_requests_patient_created");

        builder.HasIndex(e => e.ProfessionalId)
            .HasDatabaseName("ix_exam_requests_professional");

        builder.HasIndex(e => e.AppointmentId)
            .HasDatabaseName("ix_exam_requests_appointment")
            .HasFilter("appointment_id IS NOT NULL");

        builder.HasOne<Patient>()
            .WithMany()
            .HasForeignKey(e => e.PatientId)
            .HasConstraintName("fk_exam_requests_patients")
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<Professional>()
            .WithMany()
            .HasForeignKey(e => e.ProfessionalId)
            .HasConstraintName("fk_exam_requests_professionals")
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<Appointment>()
            .WithMany()
            .HasForeignKey(e => e.AppointmentId)
            .HasConstraintName("fk_exam_requests_appointments")
            .OnDelete(DeleteBehavior.Restrict);
    }
}
