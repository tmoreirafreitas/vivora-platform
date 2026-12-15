using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Vivora.Domain.Catalog;

namespace Vivora.Infrastructure.Persistence.Configurations;

/// <summary>
/// Mapeamento de specialties (DER §1.3) + seed do catálogo inicial. O rol de 12 especialidades
/// foi aprovado pelo usuário em 2026-12-10 (catálogo fixo do produto, sem escrita de usuário);
/// ampliações futuras entram por migration nova — migration aplicada é imutável. Os ids do seed
/// são fixos de propósito: a linha é referência estável e o HasData precisa de valores
/// determinísticos no snapshot.
/// </summary>
internal sealed class SpecialtyConfiguration : IEntityTypeConfiguration<Specialty>
{
    // Instante do seed inicial (2026-12-10): fixo para o snapshot ser determinístico.
    private static readonly DateTimeOffset SeedCreatedAt =
        new(2026, 12, 10, 0, 0, 0, TimeSpan.Zero);

    public void Configure(EntityTypeBuilder<Specialty> builder)
    {
        builder.ToTable("specialties");

        builder.HasKey(s => s.Id);

        builder.Property(s => s.Id)
            .HasColumnName("id")
            // PG17 não tem uuidv7(): o v7 ordenado no tempo vem da aplicação
            // (Guid.CreateVersion7) e gen_random_uuid() é a rede de segurança do banco (DER).
            .HasDefaultValueSql("gen_random_uuid()");

        builder.Property(s => s.Code)
            .HasColumnName("code")
            .IsRequired();

        // Código estável do catálogo fixo: é a chave do seed e sobrevive a renomeação do nome.
        builder.HasIndex(s => s.Code)
            .HasDatabaseName("ux_specialties_code")
            .IsUnique();

        builder.Property(s => s.Name)
            .HasColumnName("name")
            .IsRequired();

        builder.Property(s => s.Active)
            .HasColumnName("active")
            .HasDefaultValue(true);

        builder.Property(s => s.CreatedAt)
            .HasColumnName("created_at")
            .HasDefaultValueSql("now()");

        builder.HasData(
            Specialty.Create(Guid.Parse("01930000-0000-7000-8000-000000000001"), "internal_medicine", "Clínica médica", true, SeedCreatedAt),
            Specialty.Create(Guid.Parse("01930000-0000-7000-8000-000000000002"), "cardiology", "Cardiologia", true, SeedCreatedAt),
            Specialty.Create(Guid.Parse("01930000-0000-7000-8000-000000000003"), "pediatrics", "Pediatria", true, SeedCreatedAt),
            Specialty.Create(Guid.Parse("01930000-0000-7000-8000-000000000004"), "gynecology_obstetrics", "Ginecologia e obstetrícia", true, SeedCreatedAt),
            Specialty.Create(Guid.Parse("01930000-0000-7000-8000-000000000005"), "dermatology", "Dermatologia", true, SeedCreatedAt),
            Specialty.Create(Guid.Parse("01930000-0000-7000-8000-000000000006"), "orthopedics", "Ortopedia", true, SeedCreatedAt),
            Specialty.Create(Guid.Parse("01930000-0000-7000-8000-000000000007"), "ophthalmology", "Oftalmologia", true, SeedCreatedAt),
            Specialty.Create(Guid.Parse("01930000-0000-7000-8000-000000000008"), "psychiatry", "Psiquiatria", true, SeedCreatedAt),
            Specialty.Create(Guid.Parse("01930000-0000-7000-8000-000000000009"), "neurology", "Neurologia", true, SeedCreatedAt),
            Specialty.Create(Guid.Parse("01930000-0000-7000-8000-00000000000a"), "endocrinology", "Endocrinologia", true, SeedCreatedAt),
            Specialty.Create(Guid.Parse("01930000-0000-7000-8000-00000000000b"), "gastroenterology", "Gastroenterologia", true, SeedCreatedAt),
            Specialty.Create(Guid.Parse("01930000-0000-7000-8000-00000000000c"), "urology", "Urologia", true, SeedCreatedAt));
    }
}
