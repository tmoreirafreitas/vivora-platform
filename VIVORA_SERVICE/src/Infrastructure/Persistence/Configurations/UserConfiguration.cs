using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Vivora.Domain.Identity;

namespace Vivora.Infrastructure.Persistence.Configurations;

/// <summary>
/// Mapeamento de users (DER §1.1). Sem coluna role: o papel é declarado pela tabela-âncora
/// (decisão M4). Os CHECKs nomeados (ck_users_password_hash_length, ck_users_full_name_not_blank)
/// não têm API Fluent no EF Core e entram na migration como SQL explícito — os nomes do DER são
/// contrato e são verificados pelos testes de integração (IdentitySchemaIntegrationTests).
/// </summary>
internal sealed class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> builder)
    {
        builder.ToTable("users");

        builder.HasKey(u => u.Id);

        builder.Property(u => u.Id)
            .HasColumnName("id")
            // PG17 não tem uuidv7() (recurso do PG18): o v7 ordenado no tempo vem da aplicação
            // (Guid.CreateVersion7) e gen_random_uuid() é a rede de segurança do banco (DER).
            .HasDefaultValueSql("gen_random_uuid()");

        builder.Property(u => u.Email)
            .HasColumnName("email")
            .IsRequired();

        // Unicidade case-sensitive — sem citext; a aplicação normaliza em minúsculo antes de gravar.
        builder.HasIndex(u => u.Email)
            .HasDatabaseName("ux_users_email")
            .IsUnique();

        builder.Property(u => u.PasswordHash)
            .HasColumnName("password_hash")
            .IsRequired();

        builder.Property(u => u.FullName)
            .HasColumnName("full_name")
            .IsRequired();

        builder.Property(u => u.CreatedAt)
            .HasColumnName("created_at")
            .HasDefaultValueSql("now()");

        builder.Property(u => u.UpdatedAt)
            .HasColumnName("updated_at")
            .HasDefaultValueSql("now()");
    }
}
