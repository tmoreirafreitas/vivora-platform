using Npgsql;

namespace Vivora.IntegrationTests;

/// <summary>
/// Contrato do schema da disponibilidade (HU-007 — DER §2.1–2.3): a configuração é 1:1 com o
/// profissional e a duração nasce 30 dentro do CHECK 1–480; a grade guarda dia ISO 1–7 e
/// relógio local com fim depois do início; a exceção guarda tipo restrito e intervalo não
/// vazio em UTC. As asserções rodam SQL puro contra o Postgres real do fixture (ADR-0011).
/// </summary>
[Collection("vivora-api")]
public sealed class DisponibilidadeSchemaIntegrationTests
{
    private static readonly string HashValido = new('h', 60);

    private readonly VivoraPostgresFixture _postgres;

    public DisponibilidadeSchemaIntegrationTests(VivoraPostgresFixture postgres) => _postgres = postgres;

    // ── availability_settings (§2.1) ─────────────────────────────────────────────

    [Fact]
    public async Task Deve_NascerComDuracaoPadraoTrinta_QuandoConfiguracaoForCriadaSemDuracao()
    {
        var professionalId = await CriarProfessionalAsync();

        await using var connection = new NpgsqlConnection(_postgres.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            """
            INSERT INTO availability_settings (professional_id)
            VALUES (@professional_id)
            RETURNING appointment_duration_minutes, created_at
            """, connection);
        command.Parameters.AddWithValue("professional_id", professionalId);

        await using var reader = await command.ExecuteReaderAsync();
        Assert.True(await reader.ReadAsync());
        Assert.Equal(30, reader.GetInt32(0));
        Assert.False(reader.IsDBNull(1));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(481)]
    public async Task Deve_RejeitarDuracao_QuandoForaDoCheckUmA480(int duracao)
    {
        var professionalId = await CriarProfessionalAsync();

        var falha = await Assert.ThrowsAsync<PostgresException>(() =>
            InserirConfiguracaoAsync(professionalId, duracao));

        Assert.Equal(PostgresErrorCodes.CheckViolation, falha.SqlState); // 23514
        Assert.Contains("ck_availability_settings_duration", falha.Message);
    }

    [Fact]
    public async Task Deve_RejeitarConfiguracaoOrfa_QuandoProfissionalNaoExistir()
    {
        var falha = await Assert.ThrowsAsync<PostgresException>(() =>
            InserirConfiguracaoAsync(Guid.NewGuid(), 30));

        Assert.Equal(PostgresErrorCodes.ForeignKeyViolation, falha.SqlState); // 23503
        Assert.Contains("fk_availability_settings_professionals", falha.Message);
    }

    [Fact]
    public async Task Deve_RejeitarSegundaConfiguracao_QuandoProfissionalJaTiverUma()
    {
        var professionalId = await CriarProfessionalAsync();
        await InserirConfiguracaoAsync(professionalId, 30);

        var falha = await Assert.ThrowsAsync<PostgresException>(() =>
            InserirConfiguracaoAsync(professionalId, 45));

        Assert.Equal(PostgresErrorCodes.UniqueViolation, falha.SqlState); // 23505
    }

    // ── weekly_schedules (§2.2) ──────────────────────────────────────────────────

    [Fact]
    public async Task Deve_AceitarFaixaValida_QuandoDiaIsoEIntervaloCorretos()
    {
        var professionalId = await CriarProfessionalAsync();

        await InserirFaixaAsync(professionalId, weekday: 1, inicio: "08:00", fim: "12:00");

        Assert.Equal(1, await ContarFaixasAsync(professionalId));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(8)]
    public async Task Deve_RejeitarFaixa_QuandoDiaForaDeUmASete(int weekday)
    {
        var professionalId = await CriarProfessionalAsync();

        var falha = await Assert.ThrowsAsync<PostgresException>(() =>
            InserirFaixaAsync(professionalId, weekday, "08:00", "09:00"));

        Assert.Equal(PostgresErrorCodes.CheckViolation, falha.SqlState);
        Assert.Contains("ck_weekly_schedules_weekday", falha.Message);
    }

    [Fact]
    public async Task Deve_RejeitarFaixa_QuandoFimNaoPosteriorAoInicio()
    {
        var professionalId = await CriarProfessionalAsync();

        var falha = await Assert.ThrowsAsync<PostgresException>(() =>
            InserirFaixaAsync(professionalId, weekday: 2, inicio: "09:00", fim: "09:00"));

        Assert.Equal(PostgresErrorCodes.CheckViolation, falha.SqlState);
        Assert.Contains("ck_weekly_schedules_range", falha.Message);
    }

    [Fact]
    public async Task Deve_RejeitarFaixaOrfa_QuandoProfissionalNaoExistir()
    {
        var falha = await Assert.ThrowsAsync<PostgresException>(() =>
            InserirFaixaAsync(Guid.NewGuid(), weekday: 1, inicio: "08:00", fim: "09:00"));

        Assert.Equal(PostgresErrorCodes.ForeignKeyViolation, falha.SqlState);
        Assert.Contains("fk_weekly_schedules_professionals", falha.Message);
    }

    // ── availability_exceptions (§2.3) ───────────────────────────────────────────

    [Fact]
    public async Task Deve_AceitarFolgaValida_QuandoTipoEIntervaloCorretos()
    {
        var professionalId = await CriarProfessionalAsync();

        await InserirExcecaoAsync(professionalId, "day_off", "2026-12-20T11:00:00Z", "2026-12-21T11:00:00Z", null);

        Assert.Equal(1, await ContarExcecoesAsync(professionalId));
    }

    [Fact]
    public async Task Deve_RejeitarExcecao_QuandoTipoForaDaListaPermitida()
    {
        var professionalId = await CriarProfessionalAsync();

        var falha = await Assert.ThrowsAsync<PostgresException>(() =>
            InserirExcecaoAsync(professionalId, "vacation", "2026-12-20T11:00:00Z", "2026-12-20T12:00:00Z", null));

        Assert.Equal(PostgresErrorCodes.CheckViolation, falha.SqlState);
        Assert.Contains("ck_availability_exceptions_type", falha.Message);
    }

    [Fact]
    public async Task Deve_RejeitarExcecao_QuandoFimNaoPosteriorAoInicio()
    {
        var professionalId = await CriarProfessionalAsync();

        var falha = await Assert.ThrowsAsync<PostgresException>(() =>
            InserirExcecaoAsync(professionalId, "block", "2026-12-20T12:00:00Z", "2026-12-20T11:00:00Z", null));

        Assert.Equal(PostgresErrorCodes.CheckViolation, falha.SqlState);
        Assert.Contains("ck_availability_exceptions_range", falha.Message);
    }

    [Fact]
    public async Task Deve_RejeitarExcecaoOrfa_QuandoProfissionalNaoExistir()
    {
        var falha = await Assert.ThrowsAsync<PostgresException>(() =>
            InserirExcecaoAsync(Guid.NewGuid(), "holiday", "2026-12-20T11:00:00Z", "2026-12-21T11:00:00Z", null));

        Assert.Equal(PostgresErrorCodes.ForeignKeyViolation, falha.SqlState);
        Assert.Contains("fk_availability_exceptions_professionals", falha.Message);
    }

    // ── índices do DER ───────────────────────────────────────────────────────────

    [Fact]
    public async Task Deve_ExporIndicesDeLeituraDaDisponibilidade()
    {
        await using var connection = new NpgsqlConnection(_postgres.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            "SELECT indexname FROM pg_indexes WHERE tablename IN ('weekly_schedules', 'availability_exceptions')",
            connection);

        await using var reader = await command.ExecuteReaderAsync();
        var indices = new List<string>();
        while (await reader.ReadAsync())
            indices.Add(reader.GetString(0));

        Assert.Contains("ix_weekly_schedules_professional", indices);
        Assert.Contains("ix_availability_exceptions_professional_starts", indices);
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

    private async Task InserirConfiguracaoAsync(Guid professionalId, int duracao)
    {
        await using var connection = new NpgsqlConnection(_postgres.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            """
            INSERT INTO availability_settings (professional_id, appointment_duration_minutes)
            VALUES (@professional_id, @duracao)
            """, connection);
        command.Parameters.AddWithValue("professional_id", professionalId);
        command.Parameters.AddWithValue("duracao", duracao);
        await command.ExecuteNonQueryAsync();
    }

    private async Task InserirFaixaAsync(Guid professionalId, int weekday, string inicio, string fim)
    {
        await using var connection = new NpgsqlConnection(_postgres.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            """
            INSERT INTO weekly_schedules (professional_id, weekday, start_time, end_time)
            VALUES (@professional_id, @weekday, @inicio::time, @fim::time)
            """, connection);
        command.Parameters.AddWithValue("professional_id", professionalId);
        command.Parameters.AddWithValue("weekday", weekday);
        command.Parameters.AddWithValue("inicio", inicio);
        command.Parameters.AddWithValue("fim", fim);
        await command.ExecuteNonQueryAsync();
    }

    private async Task InserirExcecaoAsync(
        Guid professionalId, string tipo, string inicio, string fim, string? motivo)
    {
        await using var connection = new NpgsqlConnection(_postgres.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            """
            INSERT INTO availability_exceptions (professional_id, exception_type, starts_at, ends_at, reason)
            VALUES (@professional_id, @tipo, @inicio::timestamptz, @fim::timestamptz, @motivo)
            """, connection);
        command.Parameters.AddWithValue("professional_id", professionalId);
        command.Parameters.AddWithValue("tipo", tipo);
        command.Parameters.AddWithValue("inicio", inicio);
        command.Parameters.AddWithValue("fim", fim);
        command.Parameters.AddWithValue("motivo", (object?)motivo ?? DBNull.Value);
        await command.ExecuteNonQueryAsync();
    }

    private async Task<long> ContarFaixasAsync(Guid professionalId) =>
        await ContarAsync("weekly_schedules", professionalId);

    private async Task<long> ContarExcecoesAsync(Guid professionalId) =>
        await ContarAsync("availability_exceptions", professionalId);

    private async Task<long> ContarAsync(string tabela, Guid professionalId)
    {
        await using var connection = new NpgsqlConnection(_postgres.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            $"SELECT count(*) FROM {tabela} WHERE professional_id = @id", connection);
        command.Parameters.AddWithValue("id", professionalId);
        return Convert.ToInt64(await command.ExecuteScalarAsync());
    }
}
