using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Vivora.Domain.Clinical;
using Vivora.Domain.Identity;
using Vivora.Domain.Scheduling;

namespace Vivora.Infrastructure.Persistence.Configurations;

/// <summary>
/// Mapeamento de clinical_notes (DER §3.1 — HU-012): registro de atendimento da consulta
/// realizada, um por consulta (ux_clinical_notes_appointment), com autor e paciente
/// identificados e o índice do prontuário por paciente. O CHECK nomeado
/// ck_clinical_notes_content_not_blank entra na migration como SQL explícito: o EF Core
/// não expõe CHECK com nome via Fluent, e o nome do DER é contrato verificado pelos testes.
/// </summary>
internal sealed class ClinicalNoteConfiguration : IEntityTypeConfiguration<ClinicalNote>
{
    public void Configure(EntityTypeBuilder<ClinicalNote> builder)
    {
        builder.ToTable("clinical_notes");

        builder.HasKey(n => n.Id);

        builder.Property(n => n.Id)
            .HasColumnName("id")
            .HasDefaultValueSql("gen_random_uuid()");

        builder.Property(n => n.PatientId)
            .HasColumnName("patient_id")
            .IsRequired();

        builder.Property(n => n.ProfessionalId)
            .HasColumnName("professional_id")
            .IsRequired();

        builder.Property(n => n.AppointmentId)
            .HasColumnName("appointment_id")
            .IsRequired();

        builder.Property(n => n.Content)
            .HasColumnName("content")
            .IsRequired(); // text sem limite no banco; o teto da HU-012 é regra de aplicação/validação.

        builder.Property(n => n.CreatedAt)
            .HasColumnName("created_at")
            .HasDefaultValueSql("now()");

        builder.Property(n => n.UpdatedAt)
            .HasColumnName("updated_at")
            .HasDefaultValueSql("now()");

        // Prontuário do paciente em ordem cronológica (DER §3.1) e autoria (HU-012 AC5).
        builder.HasIndex(n => new { n.PatientId, n.CreatedAt, n.Id })
            .HasDatabaseName("ix_clinical_notes_patient_created");

        builder.HasIndex(n => n.ProfessionalId)
            .HasDatabaseName("ix_clinical_notes_professional");

        // Um registro por consulta realizada (interpretação P4 do DER).
        builder.HasIndex(n => n.AppointmentId)
            .HasDatabaseName("ux_clinical_notes_appointment")
            .IsUnique();

        builder.HasOne<Patient>()
            .WithMany()
            .HasForeignKey(n => n.PatientId)
            .HasConstraintName("fk_clinical_notes_patients")
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<Professional>()
            .WithMany()
            .HasForeignKey(n => n.ProfessionalId)
            .HasConstraintName("fk_clinical_notes_professionals")
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<Appointment>()
            .WithMany()
            .HasForeignKey(n => n.AppointmentId)
            .HasConstraintName("fk_clinical_notes_appointments")
            .OnDelete(DeleteBehavior.Restrict);
    }
}
