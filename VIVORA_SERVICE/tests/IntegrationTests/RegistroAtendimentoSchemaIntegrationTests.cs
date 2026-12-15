using Npgsql;

namespace Vivora.IntegrationTests;

/// <summary>
/// Contrato do schema do registro de atendimento (HU-012 — DER §3.1): um registro por
/// consulta (UNIQUE), conteúdo nunca em branco (CHECK nomeado) e FKs RESTRICT para paciente,
/// autor e consulta de origem. SQL puro contra o Postgres real.
/// </summary>
[Collection("vivora-api")]
public sealed class RegistroAtendimentoSchemaIntegrationTests
{
    private static readonly string HashValido = new('h', 60);

    private readonly VivoraPostgresFixture _postgres;

    public RegistroAtendimentoSchemaIntegrationTests(VivoraPostgresFixture postgres) => _postgres = postgres;

    [Fact]
    public async Task Deve_AceitarRegistroDaConsulta_QuandoOrigensExistem()
    {
        var (patientId, professionalId, consultaId) = await CriarCenarioAsync();

        var id = await InserirRegistroAsync(patientId, professionalId, consultaId, "Paciente avaliado.");

        Assert.Equal(patientId.ToString(),
            await LerCampoAsync("SELECT patient_id::text FROM clinical_notes WHERE id = @id", id));
        Assert.Equal(professionalId.ToString(),
            await LerCampoAsync("SELECT professional_id::text FROM clinical_notes WHERE id = @id", id));
        Assert.Equal(consultaId.ToString(),
            await LerCampoAsync("SELECT appointment_id::text FROM clinical_notes WHERE id = @id", id));
        Assert.Equal("Paciente avaliado.",
            await LerCampoAsync("SELECT content FROM clinical_notes WHERE id = @id", id));
        Assert.Equal("true",
            await LerCampoAsync("SELECT (created_at IS NOT NULL AND updated_at IS NOT NULL)::text FROM clinical_notes WHERE id = @id", id));
    }

    [Fact]
    public async Task Deve_RejeitarSegundoRegistroDaConsulta_QuandoUnicidadePorConsulta()
    {
        var (patientId, professionalId, consultaId) = await CriarCenarioAsync();
        await InserirRegistroAsync(patientId, professionalId, consultaId, "Primeiro registro.");

        var falha = await Assert.ThrowsAsync<PostgresException>(() =>
            InserirRegistroAsync(patientId, professionalId, consultaId, "Segundo registro."));

        Assert.Equal(PostgresErrorCodes.UniqueViolation, falha.SqlState); // 23505
        Assert.Contains("ux_clinical_notes_appointment", falha.Message);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Deve_RejeitarConteudoEmBranco_QuandoCheckNomeado(string conteudo)
    {
        var (patientId, professionalId, consultaId) = await CriarCenarioAsync();

        var falha = await Assert.ThrowsAsync<PostgresException>(() =>
            InserirRegistroAsync(patientId, professionalId, consultaId, conteudo));

        Assert.Equal(PostgresErrorCodes.CheckViolation, falha.SqlState); // 23514
        Assert.Contains("ck_clinical_notes_content_not_blank", falha.Message);
    }

    [Fact]
    public async Task Deve_RejeitarRegistro_QuandoConsultaDeOrigemNaoExiste()
    {
        var (patientId, professionalId, _) = await CriarCenarioAsync();

        var falha = await Assert.ThrowsAsync<PostgresException>(() =>
            InserirRegistroAsync(patientId, professionalId, Guid.NewGuid(), "Sem consulta."));

        Assert.Equal(PostgresErrorCodes.ForeignKeyViolation, falha.SqlState); // 23503
        Assert.Contains("fk_clinical_notes_appointments", falha.Message);
    }

    [Fact]
    public async Task Deve_RejeitarRegistro_QuandoPacienteNaoExiste()
    {
        var (_, professionalId, consultaId) = await CriarCenarioAsync();

        var falha = await Assert.ThrowsAsync<PostgresException>(() =>
            InserirRegistroAsync(Guid.NewGuid(), professionalId, consultaId, "Sem paciente."));

        Assert.Equal(PostgresErrorCodes.ForeignKeyViolation, falha.SqlState); // 23503
        Assert.Contains("fk_clinical_notes_patients", falha.Message);
    }

    [Fact]
    public async Task Deve_ExporIndicesDoProntuario_QuandoSchemaForConsultado()
    {
        Assert.Equal("ix_clinical_notes_patient_created",
            await LerExistenciaIndiceAsync("ix_clinical_notes_patient_created"));
        Assert.Equal("ix_clinical_notes_professional",
            await LerExistenciaIndiceAsync("ix_clinical_notes_professional"));
        Assert.Equal("ux_clinical_notes_appointment",
            await LerExistenciaIndiceAsync("ux_clinical_notes_appointment"));
    }

    // ── helpers ──────────────────────────────────────────────────────────────────

    private async Task<(Guid PatientId, Guid ProfessionalId, Guid ConsultaId)> CriarCenarioAsync()
    {
        var patientId = await CriarAncoraAsync("patients");
        var professionalId = await CriarAncoraAsync("professionals");
        var consultaId = await InserirConsultaAsync(patientId, professionalId);
        return (patientId, professionalId, consultaId);
    }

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
                    '2027-01-11T14:00:00Z'::timestamptz, '2027-01-11T14:30:00Z'::timestamptz,
                    30, 'completed', '2027-01-11T15:00:00Z'::timestamptz)
            RETURNING id
            """, connection);
        command.Parameters.AddWithValue("patient_id", patientId);
        command.Parameters.AddWithValue("professional_id", professionalId);
        return (Guid)(await command.ExecuteScalarAsync())!;
    }

    private async Task<Guid> InserirRegistroAsync(
        Guid patientId, Guid professionalId, Guid consultaId, string conteudo)
    {
        await using var connection = new NpgsqlConnection(_postgres.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("""
            INSERT INTO clinical_notes (patient_id, professional_id, appointment_id, content)
            VALUES (@patient_id, @professional_id, @appointment_id, @content)
            RETURNING id
            """, connection);
        command.Parameters.AddWithValue("patient_id", patientId);
        command.Parameters.AddWithValue("professional_id", professionalId);
        command.Parameters.AddWithValue("appointment_id", consultaId);
        command.Parameters.AddWithValue("content", conteudo);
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

    private async Task<string> LerExistenciaIndiceAsync(string nomeIndice)
    {
        await using var connection = new NpgsqlConnection(_postgres.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            "SELECT indexname FROM pg_indexes WHERE tablename = 'clinical_notes' AND indexname = @nome",
            connection);
        command.Parameters.AddWithValue("nome", nomeIndice);
        return Convert.ToString(await command.ExecuteScalarAsync()) ?? string.Empty;
    }
}
