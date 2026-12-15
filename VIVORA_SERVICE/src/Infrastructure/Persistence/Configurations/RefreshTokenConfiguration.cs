using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Vivora.Domain.Identity;

namespace Vivora.Infrastructure.Persistence.Configurations;

/// <summary>
/// Mapeamento de refresh_tokens (DER §1.9). Só o hash é persistido (ADR-0007); o CHECK da
/// janela (ck_refresh_tokens_window) entra na migration como SQL explícito — sem API Fluent
/// no EF Core — e é verificado pelos testes de integração.
/// </summary>
internal sealed class RefreshTokenConfiguration : IEntityTypeConfiguration<RefreshToken>
{
    public void Configure(EntityTypeBuilder<RefreshToken> builder)
    {
        builder.ToTable("refresh_tokens");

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
            .HasDatabaseName("ux_refresh_tokens_token_hash")
            .IsUnique();

        builder.Property(t => t.IssuedAt)
            .HasColumnName("issued_at")
            .HasDefaultValueSql("now()");

        builder.Property(t => t.ExpiresAt)
            .HasColumnName("expires_at")
            .IsRequired();

        builder.Property(t => t.RevokedAt)
            .HasColumnName("revoked_at");

        builder.Property(t => t.ReplacedById)
            .HasColumnName("replaced_by_id");

        // Cadeia de rotação: o token substituto aponta para o substituído (DER §1.9);
        // RESTRICT preserva a cadeia — a família é revogada, não apagada.
        builder.HasOne<RefreshToken>()
            .WithMany()
            .HasForeignKey(t => t.ReplacedById)
            .HasConstraintName("fk_refresh_tokens_refresh_tokens")
            .OnDelete(DeleteBehavior.Restrict);

        // Índice explícito da FK de rotação: a convenção do EF geraria IX_refresh_tokens_replaced_by_id,
        // fora da nomenclatura do DER (ix_<tabela>_<colunas>) — o nome aqui é contrato.
        builder.HasIndex(t => t.ReplacedById)
            .HasDatabaseName("ix_refresh_tokens_replaced_by_id");

        builder.HasIndex(t => new { t.UserId, t.ExpiresAt })
            .HasDatabaseName("ix_refresh_tokens_user");

        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(t => t.UserId)
            .HasConstraintName("fk_refresh_tokens_users")
            .OnDelete(DeleteBehavior.Restrict);
    }
}
