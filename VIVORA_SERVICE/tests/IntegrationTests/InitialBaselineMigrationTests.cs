using Npgsql;

namespace Vivora.IntegrationTests;

/// <summary>
/// A migration baseline precisa aplicar de verdade sobre banco vazio (ADR-0011) e criar a
/// extensão exigida pelo ADR-0005 — o fixture da suíte aplica as migrations, estas asserções
/// provam o resultado no schema do banco de teste.
/// </summary>
[Collection("vivora-api")]
public sealed class InitialBaselineMigrationTests
{
    private readonly VivoraPostgresFixture _postgres;

    public InitialBaselineMigrationTests(VivoraPostgresFixture postgres) => _postgres = postgres;

    [Fact]
    public async Task Deve_TerExtensaoBtreeGist_QuandoMigrationBaselineForAplicadaEmBancoVazio()
    {
        await using var connection = new NpgsqlConnection(_postgres.ConnectionString);
        await connection.OpenAsync();

        await using var command = new NpgsqlCommand(
            "SELECT extname FROM pg_extension WHERE extname = 'btree_gist'", connection);
        var extension = await command.ExecuteScalarAsync();

        Assert.Equal("btree_gist", extension);
    }

    [Fact]
    public async Task Deve_TerMigrationRegistradaNoHistorico_QuandoMigrationBaselineForAplicadaEmBancoVazio()
    {
        await using var connection = new NpgsqlConnection(_postgres.ConnectionString);
        await connection.OpenAsync();

        await using var command = new NpgsqlCommand(
            """
            SELECT count(*) FROM "__EFMigrationsHistory" WHERE "MigrationId" LIKE '%InitialBaseline'
            """, connection);
        var applied = await command.ExecuteScalarAsync();

        Assert.Equal(1L, Convert.ToInt64(applied));
    }
}
