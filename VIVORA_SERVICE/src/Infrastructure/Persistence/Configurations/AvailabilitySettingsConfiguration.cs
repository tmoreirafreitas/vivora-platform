using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Vivora.Domain.Availability;
using Vivora.Domain.Identity;

namespace Vivora.Infrastructure.Persistence.Configurations;

/// <summary>
/// Mapeamento de availability_settings (DER §2.1): a configuração de disponibilidade do
/// profissional (HU-007) — PK compartilhada com a âncora, 1:1 por construção. A duração
/// nasce 30 (DEFAULT do DER) e o CHECK <c>ck_availability_settings_duration</c> (1–480)
/// entra na migration como SQL explícito, como nos demais mapeamentos.
/// </summary>
internal sealed class AvailabilitySettingsConfiguration : IEntityTypeConfiguration<AvailabilitySettings>
{
    public void Configure(EntityTypeBuilder<AvailabilitySettings> builder)
    {
        builder.ToTable("availability_settings");

        builder.HasKey(s => s.ProfessionalId);

        builder.Property(s => s.ProfessionalId)
            .HasColumnName("professional_id")
            // O id é o do profissional correspondente — a configuração não gera id próprio (PK é a FK).
            .ValueGeneratedNever();

        builder.Property(s => s.AppointmentDurationMinutes)
            .HasColumnName("appointment_duration_minutes")
            .IsRequired()
            .HasDefaultValue(AvailabilitySettings.DefaultDurationMinutes);

        builder.Property(s => s.CreatedAt)
            .HasColumnName("created_at")
            .HasDefaultValueSql("now()");

        builder.Property(s => s.UpdatedAt)
            .HasColumnName("updated_at")
            .HasDefaultValueSql("now()");

        builder.HasOne<Professional>()
            .WithOne()
            .HasForeignKey<AvailabilitySettings>(s => s.ProfessionalId)
            .HasConstraintName("fk_availability_settings_professionals")
            .OnDelete(DeleteBehavior.Restrict);
    }
}
