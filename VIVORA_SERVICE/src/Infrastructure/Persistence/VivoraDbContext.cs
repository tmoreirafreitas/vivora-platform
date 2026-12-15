using Microsoft.EntityFrameworkCore;

namespace Vivora.Infrastructure.Persistence;

/// <summary>
/// Sessão de persistência: internal à Infrastructure,
/// sem propriedades `DbSet` — o acesso às entidades acontece nos repositórios via
/// `Set&lt;T&gt;()`; o modelo inteiro vive em `Configurations/` (uma classe
/// `IEntityTypeConfiguration&lt;T&gt;` por entidade). Nenhuma camada fora da
/// Infrastructure conhece este tipo (Premissa IV [B]).
/// </summary>
internal sealed class VivoraDbContext(DbContextOptions<VivoraDbContext> options) : DbContext(options)
{
    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(VivoraDbContext).Assembly);
}
