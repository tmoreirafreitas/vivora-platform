using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Vivora.Domain.Identity;

namespace Vivora.Infrastructure.Persistence.Configurations;

/// <summary>
/// Mapeamento de professionals (DER §1.2): a PK é a FK — 1:1 por construção com users.
/// A âncora existe para tipar as FKs do domínio (integridade declarada, não burocracia).
/// O timezone nasce America/Sao_Paulo (ADR-0006 D9); a validação do nome IANA é da aplicação.
/// </summary>
internal sealed class ProfessionalConfiguration : IEntityTypeConfiguration<Professional>
{
    public void Configure(EntityTypeBuilder<Professional> builder)
    {
        builder.ToTable("professionals");

        builder.HasKey(p => p.Id);

        builder.Property(p => p.Id)
            .HasColumnName("id")
            // O id é o do user correspondente — professionals não gera id próprio (PK é a FK).
            .ValueGeneratedNever();

        builder.Property(p => p.Timezone)
            .HasColumnName("timezone")
            .IsRequired()
            .HasDefaultValue(Professional.DefaultTimezone);

        builder.Property(p => p.CreatedAt)
            .HasColumnName("created_at")
            .HasDefaultValueSql("now()");

        // 1:1 sem navegação dos dois lados (DER §1.2); RESTRICT: o produto não exclui contas
        // em cascata — o destino de dado em exclusão é política de produto (LGPD), não cascade.
        builder.HasOne<User>()
            .WithOne()
            .HasForeignKey<Professional>(p => p.Id)
            .HasConstraintName("fk_professionals_users")
            .OnDelete(DeleteBehavior.Restrict);
    }
}
