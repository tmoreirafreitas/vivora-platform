using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Vivora.Domain.Availability;
using Vivora.Domain.Identity;

namespace Vivora.Infrastructure.Persistence.Configurations;

/// <summary>
/// Mapeamento de availability_exceptions (DER §2.3): os bloqueios pontuais do profissional
/// (HU-007) em intervalo absoluto UTC. Os CHECKs nomeados (tipo restrito e fim depois do
/// início) entram na migration como SQL explícito — o EF Core não expõe CHECK via Fluent.
/// Remover a exceção é excluir a linha, o que reabre os horários (§2.3).
/// </summary>
internal sealed class AvailabilityExceptionConfiguration : IEntityTypeConfiguration<AvailabilityException>
{
    public void Configure(EntityTypeBuilder<AvailabilityException> builder)
    {
        builder.ToTable("availability_exceptions");

        builder.HasKey(e => e.Id);

        builder.Property(e => e.Id)
            .HasColumnName("id")
            .HasDefaultValueSql("gen_random_uuid()");

        builder.Property(e => e.ProfessionalId)
            .HasColumnName("professional_id")
            .IsRequired();

        builder.Property(e => e.ExceptionType)
            .HasColumnName("exception_type")
            .IsRequired();

        builder.Property(e => e.StartsAt)
            .HasColumnName("starts_at")
            .IsRequired();

        builder.Property(e => e.EndsAt)
            .HasColumnName("ends_at")
            .IsRequired();

        builder.Property(e => e.Reason)
            .HasColumnName("reason");

        builder.Property(e => e.CreatedAt)
            .HasColumnName("created_at")
            .HasDefaultValueSql("now()");

        builder.Property(e => e.UpdatedAt)
            .HasColumnName("updated_at")
            .HasDefaultValueSql("now()");

        builder.HasIndex(e => new { e.ProfessionalId, e.StartsAt })
            .HasDatabaseName("ix_availability_exceptions_professional_starts");

        builder.HasOne<Professional>()
            .WithMany()
            .HasForeignKey(e => e.ProfessionalId)
            .HasConstraintName("fk_availability_exceptions_professionals")
            .OnDelete(DeleteBehavior.Restrict);
    }
}
