using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Vivora.Domain.Identity;

namespace Vivora.Infrastructure.Persistence.Configurations;

/// <summary>
/// Mapeamento de patients (DER §1.2): a PK é a FK — 1:1 por construção com users.
/// A âncora existe para tipar as FKs do domínio (integridade declarada, não burocracia).
/// </summary>
internal sealed class PatientConfiguration : IEntityTypeConfiguration<Patient>
{
    public void Configure(EntityTypeBuilder<Patient> builder)
    {
        builder.ToTable("patients");

        builder.HasKey(p => p.Id);

        builder.Property(p => p.Id)
            .HasColumnName("id")
            // O id é o do user correspondente — patients não gera id próprio (PK é a FK).
            .ValueGeneratedNever();

        builder.Property(p => p.CreatedAt)
            .HasColumnName("created_at")
            .HasDefaultValueSql("now()");

        // 1:1 sem navegação dos dois lados (DER §1.2); RESTRICT: o produto não exclui contas
        // em cascata — o destino de dado clínico em exclusão é a pendência P6 (LGPD), não cascade.
        builder.HasOne<User>()
            .WithOne()
            .HasForeignKey<Patient>(p => p.Id)
            .HasConstraintName("fk_patients_users")
            .OnDelete(DeleteBehavior.Restrict);
    }
}
