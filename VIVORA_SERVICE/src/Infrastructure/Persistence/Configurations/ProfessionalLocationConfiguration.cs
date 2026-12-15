using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Vivora.Domain.Identity;
using Vivora.Domain.Profiles;

namespace Vivora.Infrastructure.Persistence.Configurations;

/// <summary>
/// Mapeamento de professional_locations (DER §1.6): o local único de atendimento do
/// profissional (HU-004) — <c>ux_professional_locations_professional</c> garante um só local
/// por profissional no banco. Cidade obrigatória (CHECK nomeado na migration, como nos
/// demais mapeamentos: o EF Core não expõe CHECK via Fluent) e eixo do refinamento da busca
/// (HU-006), sustentado por ix_professional_locations_city. RESTRICT como toda FK do produto.
/// </summary>
internal sealed class ProfessionalLocationConfiguration : IEntityTypeConfiguration<ProfessionalLocation>
{
    public void Configure(EntityTypeBuilder<ProfessionalLocation> builder)
    {
        builder.ToTable("professional_locations");

        builder.HasKey(l => l.Id);

        builder.Property(l => l.Id)
            .HasColumnName("id")
            // PG17 não tem uuidv7(): o v7 vem da aplicação e gen_random_uuid() é a rede (DER).
            .HasDefaultValueSql("gen_random_uuid()");

        builder.Property(l => l.ProfessionalId)
            .HasColumnName("professional_id")
            .ValueGeneratedNever();

        builder.Property(l => l.Address)
            .HasColumnName("address");

        builder.Property(l => l.City)
            .HasColumnName("city")
            .IsRequired();

        builder.Property(l => l.Region)
            .HasColumnName("region");

        builder.Property(l => l.CreatedAt)
            .HasColumnName("created_at")
            .HasDefaultValueSql("now()");

        builder.Property(l => l.UpdatedAt)
            .HasColumnName("updated_at")
            .HasDefaultValueSql("now()");

        // Local único por profissional (HU-004 AC1): a segunda linha é recusada no banco.
        builder.HasIndex(l => l.ProfessionalId)
            .HasDatabaseName("ux_professional_locations_professional")
            .IsUnique();

        // Refinamento por cidade/região da busca (HU-006 AC2).
        builder.HasIndex(l => new { l.City, l.Region })
            .HasDatabaseName("ix_professional_locations_city");

        builder.HasOne<Professional>()
            .WithMany()
            .HasForeignKey(l => l.ProfessionalId)
            .HasConstraintName("fk_professional_locations_professionals")
            .OnDelete(DeleteBehavior.Restrict);
    }
}
