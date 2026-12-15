using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Vivora.Domain.Identity;

namespace Vivora.Infrastructure.Persistence.Configurations;

/// <summary>
/// Mapeamento de admins (DER §1.2): a PK é a FK — 1:1 por construção com users. A âncora
/// existe para tipar as FKs do domínio: credentialing_reviews.reviewer_admin_id aponta para
/// cá, e só conta com esta âncora consegue registrar uma análise (HU-005).
/// </summary>
internal sealed class AdminConfiguration : IEntityTypeConfiguration<Admin>
{
    public void Configure(EntityTypeBuilder<Admin> builder)
    {
        builder.ToTable("admins");

        builder.HasKey(a => a.Id);

        builder.Property(a => a.Id)
            .HasColumnName("id")
            // O id é o do user correspondente — admins não gera id próprio (PK é a FK).
            .ValueGeneratedNever();

        builder.Property(a => a.CreatedAt)
            .HasColumnName("created_at")
            .HasDefaultValueSql("now()");

        // 1:1 sem navegação dos dois lados (DER §1.2); RESTRICT como toda FK do produto.
        builder.HasOne<User>()
            .WithOne()
            .HasForeignKey<Admin>(a => a.Id)
            .HasConstraintName("fk_admins_users")
            .OnDelete(DeleteBehavior.Restrict);
    }
}
