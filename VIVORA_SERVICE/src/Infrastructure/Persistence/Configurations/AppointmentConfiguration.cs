using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Vivora.Domain.Identity;
using Vivora.Domain.Scheduling;

namespace Vivora.Infrastructure.Persistence.Configurations;

/// <summary>
/// Mapeamento de appointments (DER §2.4): a consulta confirmada no instante da escolha (HU-008),
/// com intervalo absoluto em UTC e duração congelada. A garantia de não-conflito NÃO mora aqui:
/// a coluna gerada <c>active_range</c> e as duas EXCLUDE do ADR-0005 entram na migration como SQL
/// explícito (DER §5) — o EF não modela constraint de exclusão gist. O status nasce
/// <c>scheduled</c> (DEFAULT do DER) e os CHECKs nomeados entram na migration.
/// </summary>
internal sealed class AppointmentConfiguration : IEntityTypeConfiguration<Appointment>
{
    public void Configure(EntityTypeBuilder<Appointment> builder)
    {
        builder.ToTable("appointments");

        builder.HasKey(a => a.Id);

        builder.Property(a => a.Id)
            .HasColumnName("id")
            .HasDefaultValueSql("gen_random_uuid()");

        builder.Property(a => a.PatientId)
            .HasColumnName("patient_id")
            .IsRequired();

        builder.Property(a => a.ProfessionalId)
            .HasColumnName("professional_id")
            .IsRequired();

        builder.Property(a => a.StartsAt)
            .HasColumnName("starts_at")
            .IsRequired();

        builder.Property(a => a.EndsAt)
            .HasColumnName("ends_at")
            .IsRequired();

        builder.Property(a => a.DurationMinutes)
            .HasColumnName("duration_minutes")
            .IsRequired();

        builder.Property(a => a.Status)
            .HasColumnName("status")
            .IsRequired()
            .HasDefaultValue(AppointmentStatus.Scheduled);

        builder.Property(a => a.CancelledByUserId)
            .HasColumnName("cancelled_by_user_id");

        builder.Property(a => a.CancelledAt)
            .HasColumnName("cancelled_at");

        builder.Property(a => a.CompletedAt)
            .HasColumnName("completed_at");

        builder.Property(a => a.CreatedAt)
            .HasColumnName("created_at")
            .HasDefaultValueSql("now()");

        builder.Property(a => a.UpdatedAt)
            .HasColumnName("updated_at")
            .HasDefaultValueSql("now()");

        // Agenda do profissional, histórico do paciente e a varredura do lembrete (HU-011).
        builder.HasIndex(a => new { a.ProfessionalId, a.StartsAt })
            .HasDatabaseName("ix_appointments_professional_starts");

        builder.HasIndex(a => new { a.PatientId, a.StartsAt })
            .HasDatabaseName("ix_appointments_patient_starts");

        builder.HasIndex(a => a.StartsAt)
            .HasDatabaseName("ix_appointments_reminder_window")
            .HasFilter("status = 'scheduled'");

        builder.HasIndex(a => a.CancelledByUserId)
            .HasDatabaseName("ix_appointments_cancelled_by");

        builder.HasOne<Patient>()
            .WithMany()
            .HasForeignKey(a => a.PatientId)
            .HasConstraintName("fk_appointments_patients")
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<Professional>()
            .WithMany()
            .HasForeignKey(a => a.ProfessionalId)
            .HasConstraintName("fk_appointments_professionals")
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(a => a.CancelledByUserId)
            .HasConstraintName("fk_appointments_cancelled_by_users")
            .OnDelete(DeleteBehavior.Restrict);
    }
}
