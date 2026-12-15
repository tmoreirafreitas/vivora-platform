using Npgsql;

namespace Vivora.IntegrationTests;

/// <summary>
/// Contrato do schema do pedido de exames (HU-014 — DER §3.2): exames nunca em branco (CHECK
/// nomeado), instruções opcionais, consulta de origem opcional e FKs RESTRICT para paciente,
/// autor e consulta. SQL puro contra o Postgres real.
/// </summary>
[Collection("vivora-api")]
public sealed class PedidoExamesSchemaIntegrationTests
{
    private static readonly string HashValido = new('h', 60);

    private readonly VivoraPostgresFixture _postgres;

    public PedidoExamesSchemaIntegrationTests(VivoraPostgresFixture postgres) => _postgres = postgres;

    [Fact]
    public async Task Deve_AceitarPedidoSemConsultaDeOrigem_QuandoPacienteEAutorExistem()
    {
        var (patientId, professionalId) = await CriarCenarioAsync();

        var id = await InserirPedidoAsync(patientId, professionalId, null, "Hemograma.", null);

        Assert.Equal("Hemograma.",
            await LerCampoAsync("SELECT exams_text FROM exam_requests WHERE id = @id", id));
        Assert.Equal("true",
            await LerCampoAsync("SELECT (appointment_id IS NULL AND instructions_text IS NULL)::text FROM exam_requests WHERE id = @id", id));
        Assert.Equal("true",
            await LerCampoAsync("SELECT (created_at IS NOT NULL AND updated_at IS NOT NULL)::text FROM exam_requests WHERE id = @id", id));
    }

    [Fact]
    public async Task Deve_AceitarVariosPedidosDaMesmaConsulta_QuandoOrigemInformada()
    {
        var (patientId, professionalId) = await CriarCenarioAsync();
        var consultaId = await InserirConsultaAsync(patientId, professionalId);

        await InserirPedidoAsync(patientId, professionalId, consultaId, "Hemograma.", "Jejum de 8 horas.");
        var segundo = await InserirPedidoAsync(patientId, professionalId, consultaId, "Raio X de tórax.", null);

        Assert.Equal(consultaId.ToString(),
            await LerCampoAsync("SELECT appointment_id::text FROM exam_requests WHERE id = @id", segundo));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Deve_RejeitarExamesEmBranco_QuandoCheckNomeado(string exames)
    {
        var (patientId, professionalId) = await CriarCenarioAsync();

        var falha = await Assert.ThrowsAsync<PostgresException>(() =>
            InserirPedidoAsync(patientId, professionalId, null, exames, null));

        Assert.Equal(PostgresErrorCodes.CheckViolation, falha.SqlState); // 23514
        Assert.Contains("ck_exam_requests_exams_not_blank", falha.Message);
    }

    [Fact]
    public async Task Deve_RejeitarPedido_QuandoPacienteNaoExiste()
    {
        var (_, professionalId) = await CriarCenarioAsync();

        var falha = await Assert.ThrowsAsync<PostgresException>(() =>
            InserirPedidoAsync(Guid.NewGuid(), professionalId, null, "Hemograma.", null));

        Assert.Equal(PostgresErrorCodes.ForeignKeyViolation, falha.SqlState); // 23503
        Assert.Contains("fk_exam_requests_patients", falha.Message);
    }

    [Fact]
    public async Task Deve_RejeitarPedido_QuandoAutorNaoEProfissional()
    {
        var (patientId, _) = await CriarCenarioAsync();

        var falha = await Assert.ThrowsAsync<PostgresException>(() =>
            InserirPedidoAsync(patientId, Guid.NewGuid(), null, "Hemograma.", null));

        Assert.Equal(PostgresErrorCodes.ForeignKeyViolation, falha.SqlState); // 23503
        Assert.Contains("fk_exam_requests_professionals", falha.Message);
    }

    [Fact]
    public async Task Deve_RejeitarPedido_QuandoConsultaDeOrigemNaoExiste()
    {
        var (patientId, professionalId) = await CriarCenarioAsync();

        var falha = await Assert.ThrowsAsync<PostgresException>(() =>
            InserirPedidoAsync(patientId, professionalId, Guid.NewGuid(), "Hemograma.", null));

        Assert.Equal(PostgresErrorCodes.ForeignKeyViolation, falha.SqlState); // 23503
        Assert.Contains("fk_exam_requests_appointments", falha.Message);
    }

    [Fact]
    public async Task Deve_ExporIndicesDoPedido_QuandoSchemaForConsultado()
    {
        Assert.Equal("ix_exam_requests_patient_created",
            await LerIndiceAsync("ix_exam_requests_patient_created"));
        Assert.Equal("ix_exam_requests_professional",
            await LerIndiceAsync("ix_exam_requests_professional"));
        Assert.Contains("WHERE (appointment_id IS NOT NULL)",
            await LerDefinicaoIndiceAsync("ix_exam_requests_appointment"));
    }

    // ── helpers ──────────────────────────────────────────────────────────────────

    private async Task<(Guid PatientId, Guid ProfessionalId)> CriarCenarioAsync() =>
        (await CriarAncoraAsync("patients"), await CriarAncoraAsync("professionals"));

    private async Task<Guid> CriarAncoraAsync(string tabela)
    {
        await using var connection = new NpgsqlConnection(_postgres.ConnectionString);
        await connection.OpenAsync();
        await using var comandoUsuario = new NpgsqlCommand("""
            INSERT INTO users (email, password_hash, full_name)
            VALUES (@email, @password_hash, @full_name)
            RETURNING id
            """, connection);
        comandoUsuario.Parameters.AddWithValue("email", $"usuario-{Guid.NewGuid():N}@vivora.test");
        comandoUsuario.Parameters.AddWithValue("password_hash", HashValido);
        comandoUsuario.Parameters.AddWithValue("full_name", "Usuario da Teste");
        var userId = (Guid)(await comandoUsuario.ExecuteScalarAsync())!;

        await using var comandoAncora = new NpgsqlCommand(
            $"INSERT INTO {tabela} (id) VALUES (@id)", connection);
        comandoAncora.Parameters.AddWithValue("id", userId);
        await comandoAncora.ExecuteNonQueryAsync();
        return userId;
    }

    private async Task<Guid> InserirConsultaAsync(Guid patientId, Guid professionalId)
    {
        await using var connection = new NpgsqlConnection(_postgres.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("""
            INSERT INTO appointments
                (patient_id, professional_id, starts_at, ends_at, duration_minutes, status, completed_at)
            VALUES (@patient_id, @professional_id,
                    '2027-02-11T14:00:00Z'::timestamptz, '2027-02-11T14:30:00Z'::timestamptz,
                    30, 'completed', '2027-02-11T15:00:00Z'::timestamptz)
            RETURNING id
            """, connection);
        command.Parameters.AddWithValue("patient_id", patientId);
        command.Parameters.AddWithValue("professional_id", professionalId);
        return (Guid)(await command.ExecuteScalarAsync())!;
    }

    private async Task<Guid> InserirPedidoAsync(
        Guid patientId, Guid professionalId, Guid? consultaId, string exames, string? instrucoes)
    {
        await using var connection = new NpgsqlConnection(_postgres.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("""
            INSERT INTO exam_requests (patient_id, professional_id, appointment_id, exams_text, instructions_text)
            VALUES (@patient_id, @professional_id, @appointment_id, @exams_text, @instructions_text)
            RETURNING id
            """, connection);
        command.Parameters.AddWithValue("patient_id", patientId);
        command.Parameters.AddWithValue("professional_id", professionalId);
        command.Parameters.AddWithValue("appointment_id", (object?)consultaId ?? DBNull.Value);
        command.Parameters.AddWithValue("exams_text", exames);
        command.Parameters.AddWithValue("instructions_text", (object?)instrucoes ?? DBNull.Value);
        return (Guid)(await command.ExecuteScalarAsync())!;
    }

    private async Task<string> LerCampoAsync(string sql, Guid id)
    {
        await using var connection = new NpgsqlConnection(_postgres.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.AddWithValue("id", id);
        return Convert.ToString(await command.ExecuteScalarAsync()) ?? string.Empty;
    }

    private Task<string> LerIndiceAsync(string nomeIndice) =>
        LerDoCatalogoAsync("indexname", nomeIndice);

    private Task<string> LerDefinicaoIndiceAsync(string nomeIndice) =>
        LerDoCatalogoAsync("indexdef", nomeIndice);

    private async Task<string> LerDoCatalogoAsync(string coluna, string nomeIndice)
    {
        await using var connection = new NpgsqlConnection(_postgres.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            $"SELECT {coluna} FROM pg_indexes WHERE tablename = 'exam_requests' AND indexname = @nome",
            connection);
        command.Parameters.AddWithValue("nome", nomeIndice);
        return Convert.ToString(await command.ExecuteScalarAsync()) ?? string.Empty;
    }
}
