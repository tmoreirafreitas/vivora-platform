using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Vivora.Infrastructure.Persistence;

/// <summary>
/// Fábrica usada somente em tempo de design (dotnet ef migrations / database update).
/// Internal como o próprio contexto: nenhum tipo de persistência é público fora
/// dos contratos. Conexão pela variável de ambiente
/// VIVORA_CONNECTIONSTRING, com fallback para o Postgres de desenvolvimento do
/// ADR-0012 (crédenciais descartáveis, dev-only).
/// </summary>
internal sealed class VivoraDbContextFactory : IDesignTimeDbContextFactory<VivoraDbContext>
{
    public VivoraDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable("VIVORA_CONNECTIONSTRING")
            ?? "Host=localhost;Port=5432;Database=vivora;Username=vivora;Password=vivora";

        var options = new DbContextOptionsBuilder<VivoraDbContext>()
            .UseNpgsql(connectionString)
            .Options;

        return new VivoraDbContext(options);
    }
}
