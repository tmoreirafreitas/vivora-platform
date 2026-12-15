using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Vivora.Domain.Identity;

namespace Vivora.Infrastructure.Persistence.Configurations;

/// <summary>
/// Mapeamento de password_reset_tokens (DER §1.10). Uso único (HU-002 AC5): UsedAt marca o
/// consumo; o índice parcial ix_password_reset_tokens_open cobre só os tokens ainda abertos.
/// O CHECK da janela (ck_password_reset_tokens_window) entra na migration como SQL explícito.
/// </summary>
internal sealed class PasswordResetTokenConfiguration : IEntityTypeConfiguration<PasswordResetToken>
{
    public void Configure(EntityTypeBuilder<PasswordResetToken> builder)
    {
        builder.ToTable("password_reset_tokens");

        builder.HasKey(t => t.Id);

        builder.Property(t => t.Id)
            .HasColumnName("id")
            .HasDefaultValueSql("gen_random_uuid()");

        builder.Property(t => t.UserId)
            .HasColumnName("user_id")
            .IsRequired();

        builder.Property(t => t.TokenHash)
            .HasColumnName("token_hash")
            .IsRequired();

        builder.HasIndex(t => t.TokenHash)
            .HasDatabaseName("ux_password_reset_tokens_token_hash")
            .IsUnique();

        builder.Property(t => t.CreatedAt)
            .HasColumnName("created_at")
            .HasDefaultValueSql("now()");

        builder.Property(t => t.ExpiresAt)
            .HasColumnName("expires_at")
            .IsRequired();

        builder.Property(t => t.UsedAt)
            .HasColumnName("used_at");

        builder.HasIndex(t => t.UserId)
            .HasDatabaseName("ix_password_reset_tokens_user");

        // Parcial: o índice existe para a busca do token aberto (uso único), não para a tabela toda.
        builder.HasIndex(t => t.UserId)
            .HasDatabaseName("ix_password_reset_tokens_open")
            .HasFilter("used_at IS NULL");

        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(t => t.UserId)
            .HasConstraintName("fk_password_reset_tokens_users")
            .OnDelete(DeleteBehavior.Restrict);
    }
}
