using Npgsql;

namespace Vivora.IntegrationTests;

/// <summary>
/// Contrato do schema da validação de profissionais (HU-005 — DER §1.2 e §1.8): a âncora
/// admins é 1:1 com users (RESTRICT), a análise de credenciamento aponta para o profissional
/// e para o administrador autor (FK declarativa: só quem tem âncora admin registra análise —
/// HU-005 AC6), a decisão é restrita a (approved, rejected) e a rejeição sem motivo é
/// recusada pelo CHECK. As asserções rodam SQL puro contra o Postgres real do fixture
/// (ADR-0011), como no schema da HU-003.
/// </summary>
[Collection("vivora-api")]
public sealed class ValidacaoProfissionaisSchemaIntegrationTests
{
    private static readonly string HashValido = new('h', 60);

    private readonly VivoraPostgresFixture _postgres;

    public ValidacaoProfissionaisSchemaIntegrationTests(VivoraPostgresFixture postgres) => _postgres = postgres;

    // ── admins (§1.2) ──────────────────────────────────────────────────────────────

    [Fact]
    public async Task Deve_RejeitarAdminOrfao_QuandoIdNaoCorresponderAUser()
    {
        var falha = await Assert.ThrowsAsync<PostgresException>(() => InserirAdminAsync(Guid.NewGuid()));

        Assert.Equal(PostgresErrorCodes.ForeignKeyViolation, falha.SqlState); // 23503
        Assert.Contains("fk_admins_users", falha.Message);
    }

    [Fact]
    public async Task Deve_RestringirExclusaoDeUser_QuandoAdminExistir()
    {
        var adminId = await CriarAdminAsync();

        var falha = await Assert.ThrowsAsync<PostgresException>(
            () => ExecutarAsync($"DELETE FROM users WHERE id = '{adminId}'"));

        Assert.Equal(PostgresErrorCodes.ForeignKeyViolation, falha.SqlState);
        Assert.Contains("fk_admins_users", falha.Message);
    }

    // ── credentialing_reviews (§1.8) ───────────────────────────────────────────────

    [Fact]
    public async Task Deve_RejeitarRevisao_QuandoRevisorNaoForAdministrador()
    {
        var professionalId = await CriarProfessionalAsync();
        var naoAdminId = await CriarUsuarioAsync();

        var falha = await Assert.ThrowsAsync<PostgresException>(() =>
            InserirRevisaoAsync(professionalId, naoAdminId, "approved", null));

        Assert.Equal(PostgresErrorCodes.ForeignKeyViolation, falha.SqlState);
        Assert.Contains("fk_credentialing_reviews_admins", falha.Message);
    }

    [Fact]
    public async Task Deve_RejeitarRevisaoOrfa_QuandoProfissionalNaoExistir()
    {
        var adminId = await CriarAdminAsync();

        var falha = await Assert.ThrowsAsync<PostgresException>(() =>
            InserirRevisaoAsync(Guid.NewGuid(), adminId, "approved", null));

        Assert.Equal(PostgresErrorCodes.ForeignKeyViolation, falha.SqlState);
        Assert.Contains("fk_credentialing_reviews_professionals", falha.Message);
    }

    [Fact]
    public async Task Deve_RejeitarRejeicaoSemMotivo_QuandoReasonForNulo()
    {
        var professionalId = await CriarProfessionalAsync();
        var adminId = await CriarAdminAsync();

        var falha = await Assert.ThrowsAsync<PostgresException>(() =>
            InserirRevisaoAsync(professionalId, adminId, "rejected", null));

        Assert.Equal(PostgresErrorCodes.CheckViolation, falha.SqlState); // 23514
        Assert.Contains("ck_credentialing_reviews_rejection_reason", falha.Message);
    }

    [Fact]
    public async Task Deve_RejeitarDecisaoInvalida_QuandoDecisionForaDaListaPermitida()
    {
        var professionalId = await CriarProfessionalAsync();
        var adminId = await CriarAdminAsync();

        var falha = await Assert.ThrowsAsync<PostgresException>(() =>
            InserirRevisaoAsync(professionalId, adminId, "pending", null));

        Assert.Equal(PostgresErrorCodes.CheckViolation, falha.SqlState);
        Assert.Contains("ck_credentialing_reviews_decision", falha.Message);
    }

    [Fact]
    public async Task Deve_AceitarAprovacaoSemMotivo_QuandoAdminEProfissionalValidos()
    {
        var professionalId = await CriarProfessionalAsync();
        var adminId = await CriarAdminAsync();

        await using var connection = new NpgsqlConnection(_postgres.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            """
            INSERT INTO credentialing_reviews (professional_id, reviewer_admin_id, decision, reason)
            VALUES (@professional_id, @reviewer_admin_id, 'approved', NULL)
            RETURNING decision, reason, decided_at
            """, connection);
        command.Parameters.AddWithValue("professional_id", professionalId);
        command.Parameters.AddWithValue("reviewer_admin_id", adminId);

        await using var reader = await command.ExecuteReaderAsync();
        Assert.True(await reader.ReadAsync());
        Assert.Equal("approved", reader.GetString(0));
        Assert.True(reader.IsDBNull(1));
        Assert.False(reader.IsDBNull(2));
    }

    // ── helpers de insert (SQL puro, parâmetros tipados) ───────────────────────────

    private async Task<Guid> CriarUsuarioAsync()
    {
        await using var connection = new NpgsqlConnection(_postgres.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            """
            INSERT INTO users (email, password_hash, full_name)
            VALUES (@email, @password_hash, @full_name)
            RETURNING id
            """, connection);
        command.Parameters.AddWithValue("email", $"usuario-{Guid.NewGuid():N}@vivora.test");
        command.Parameters.AddWithValue("password_hash", HashValido);
        command.Parameters.AddWithValue("full_name", "Usuario da Teste");
        var id = await command.ExecuteScalarAsync();
        return (Guid)id!;
    }

    private async Task InserirAdminAsync(Guid id)
    {
        await using var connection = new NpgsqlConnection(_postgres.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            "INSERT INTO admins (id) VALUES (@id)", connection);
        command.Parameters.AddWithValue("id", id);
        await command.ExecuteNonQueryAsync();
    }

    private async Task<Guid> CriarAdminAsync()
    {
        var userId = await CriarUsuarioAsync();
        await InserirAdminAsync(userId);
        return userId;
    }

    private async Task<Guid> CriarProfessionalAsync()
    {
        var userId = await CriarUsuarioAsync();
        await using var connection = new NpgsqlConnection(_postgres.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            "INSERT INTO professionals (id) VALUES (@id)", connection);
        command.Parameters.AddWithValue("id", userId);
        await command.ExecuteNonQueryAsync();
        return userId;
    }

    private async Task InserirRevisaoAsync(
        Guid professionalId, Guid reviewerAdminId, string decision, string? reason)
    {
        await using var connection = new NpgsqlConnection(_postgres.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            """
            INSERT INTO credentialing_reviews (professional_id, reviewer_admin_id, decision, reason)
            VALUES (@professional_id, @reviewer_admin_id, @decision, @reason)
            """, connection);
        command.Parameters.AddWithValue("professional_id", professionalId);
        command.Parameters.AddWithValue("reviewer_admin_id", reviewerAdminId);
        command.Parameters.AddWithValue("decision", decision);
        command.Parameters.AddWithValue("reason", (object?)reason ?? DBNull.Value);
        await command.ExecuteNonQueryAsync();
    }

    private async Task ExecutarAsync(string sql)
    {
        await using var connection = new NpgsqlConnection(_postgres.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }
}
