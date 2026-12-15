using Testcontainers.PostgreSql;
using Microsoft.EntityFrameworkCore;
using Vivora.Infrastructure.Persistence;

namespace Vivora.IntegrationTests;

/// <summary>
/// Banco isolado da suíte (ADR-0011): Testcontainers com a mesma imagem do ambiente de
/// desenvolvimento (ADR-0012, postgres:17-alpine) e as migrations aplicadas no início —
/// cada execução valida a migration baseline contra um banco vazio, como exige o ADR.
/// </summary>
public sealed class VivoraPostgresFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17-alpine")
        .WithDatabase("vivora")
        .WithUsername("vivora")
        .WithPassword("vivora")
        .Build();

    public string ConnectionString => _postgres.GetConnectionString();

    public async Task InitializeAsync()
    {
        await _postgres.StartAsync();

        await using var context = CreateContext(ConnectionString);
        await context.Database.MigrateAsync();
    }

    public async Task DisposeAsync() => await _postgres.DisposeAsync();

    // internal: o contexto é internal na Infrastructure (friend só desta suíte) — método
    // público retornando tipo internal seria acessibilidade inconsistente (CS0050).
    internal static VivoraDbContext CreateContext(string connectionString)
    {
        var options = new DbContextOptionsBuilder<VivoraDbContext>()
            .UseNpgsql(connectionString)
            .Options;
        return new VivoraDbContext(options);
    }
}
