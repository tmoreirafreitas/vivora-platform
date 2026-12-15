using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Vivora.Domain.Availability;
using Vivora.Domain.Identity;

namespace Vivora.Infrastructure.Persistence.Configurations;

/// <summary>
/// Mapeamento de weekly_schedules (DER §2.2): as faixas da grade semanal recorrente
/// (HU-007), guardadas como relógio local sem fuso (§2.2 — interpretadas no timezone do
/// profissional ao expandir). Os CHECKs nomeados (dia ISO 1–7 e fim depois do início)
/// entram na migration como SQL explícito — o EF Core não expõe CHECK via Fluent.
/// </summary>
internal sealed class WeeklyScheduleConfiguration : IEntityTypeConfiguration<WeeklySchedule>
{
    public void Configure(EntityTypeBuilder<WeeklySchedule> builder)
    {
        builder.ToTable("weekly_schedules");

        builder.HasKey(w => w.Id);

        builder.Property(w => w.Id)
            .HasColumnName("id")
            .HasDefaultValueSql("gen_random_uuid()");

        builder.Property(w => w.ProfessionalId)
            .HasColumnName("professional_id")
            .IsRequired();

        builder.Property(w => w.Weekday)
            .HasColumnName("weekday")
            .HasColumnType("smallint")
            .IsRequired();

        builder.Property(w => w.StartTime)
            .HasColumnName("start_time")
            .HasColumnType("time")
            .IsRequired();

        builder.Property(w => w.EndTime)
            .HasColumnName("end_time")
            .HasColumnType("time")
            .IsRequired();

        builder.Property(w => w.CreatedAt)
            .HasColumnName("created_at")
            .HasDefaultValueSql("now()");

        builder.Property(w => w.UpdatedAt)
            .HasColumnName("updated_at")
            .HasDefaultValueSql("now()");

        builder.HasIndex(w => new { w.ProfessionalId, w.Weekday })
            .HasDatabaseName("ix_weekly_schedules_professional");

        builder.HasOne<Professional>()
            .WithMany()
            .HasForeignKey(w => w.ProfessionalId)
            .HasConstraintName("fk_weekly_schedules_professionals")
            .OnDelete(DeleteBehavior.Restrict);
    }
}
