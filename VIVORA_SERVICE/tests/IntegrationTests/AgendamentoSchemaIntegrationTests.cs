using Npgsql;

namespace Vivora.IntegrationTests;

/// <summary>
/// Contrato do schema do agendamento (HU-008 — DER §2.4/§2.5/§5): a consulta guarda o intervalo
/// absoluto e a duração congelada; a coluna gerada <c>active_range</c> carrega o tstzrange '[)'
/// só enquanto a consulta está de pé e as duas EXCLUDE recusam sobreposição do profissional e do
/// paciente (SQLSTATE 23P01, ADR-0005) — inclusive sob concorrência, que a suíte de integração do
/// caso de uso exercita pela API. As asserções rodam SQL puro contra o Postgres real (ADR-0011).
/// </summary>
[Collection("vivora-api")]
public sealed class AgendamentoSchemaIntegrationTests
{
    private static readonly string HashValido = new('h', 60);

    private readonly VivoraPostgresFixture _postgres;

    public AgendamentoSchemaIntegrationTests(VivoraPostgresFixture postgres) => _postgres = postgres;

    // ── appointments: nascimento e intervalo protegido ───────────────────────────

    [Fact]
    public async Task Deve_NascerAgendadaComIntervaloProtegido_QuandoConsultaForCriada()
    {
        var (patientId, professionalId) = await CriarParAsync();

        var id = await InserirConsultaAsync(patientId, professionalId,
            "2027-01-11T11:00:00Z", "2027-01-11T11:30:00Z", duracao: 30, status: "scheduled");

        Assert.Equal(
            "[\"2027-01-11 11:00:00+00\",\"2027-01-11 11:30:00+00\")",
            await LerCampoAsync("SELECT active_range::text FROM appointments WHERE id = @id", id));
        Assert.Equal("scheduled",
            await LerCampoAsync("SELECT status FROM appointments WHERE id = @id", id));
    }

    [Fact]
    public async Task Deve_RejeitarSobreposicaoDoProfissional_QuandoOutroPacienteDisputarOHorario()
    {
        var (patientId, professionalId) = await CriarParAsync();
        var outroPaciente = await CriarPatientAsync();
        await InserirConsultaAsync(patientId, professionalId,
            "2027-01-11T11:00:00Z", "2027-01-11T11:30:00Z", 30, "scheduled");

        var falha = await Assert.ThrowsAsync<PostgresException>(() =>
            InserirConsultaAsync(outroPaciente, professionalId,
                "2027-01-11T11:15:00Z", "2027-01-11T11:45:00Z", 30, "scheduled"));

        Assert.Equal(PostgresErrorCodes.ExclusionViolation, falha.SqlState); // 23P01
        Assert.Contains("ex_appointments_no_overlap_professional", falha.Message);
    }

    [Fact]
    public async Task Deve_RejeitarSobreposicaoDoPaciente_QuandoProfissionalForDiferente()
    {
        var (patientId, professionalId) = await CriarParAsync();
        var outroProfissional = await CriarProfessionalAsync();
        await InserirConsultaAsync(patientId, professionalId,
            "2027-01-11T11:00:00Z", "2027-01-11T11:30:00Z", 30, "scheduled");

        var falha = await Assert.ThrowsAsync<PostgresException>(() =>
            InserirConsultaAsync(patientId, outroProfissional,
                "2027-01-11T11:00:00Z", "2027-01-11T11:30:00Z", 30, "scheduled"));

        Assert.Equal(PostgresErrorCodes.ExclusionViolation, falha.SqlState); // 23P01
        Assert.Contains("ex_appointments_no_overlap_patient", falha.Message);
    }

    [Fact]
    public async Task Deve_AceitarHorarioEncostado_QuandoConsultaTerminarNoInicioDaOutra()
    {
        var (patientId, professionalId) = await CriarParAsync();
        await InserirConsultaAsync(patientId, professionalId,
            "2027-01-11T11:00:00Z", "2027-01-11T11:30:00Z", 30, "scheduled");

        // '[)': a consulta das 11:30 não conflita com a que termina às 11:30.
        await InserirConsultaAsync(patientId, professionalId,
            "2027-01-11T11:30:00Z", "2027-01-11T12:00:00Z", 30, "scheduled");

        Assert.Equal(2, await ContarConsultasAsync(professionalId));
    }

    [Fact]
    public async Task Deve_LiberarHorario_QuandoConsultaForCanceladaOuConcluida()
    {
        var (patientId, professionalId) = await CriarParAsync();
        var cancelada = await InserirConsultaAsync(patientId, professionalId,
            "2027-01-11T11:00:00Z", "2027-01-11T11:30:00Z", 30, "cancelled",
            canceladaPor: patientId, canceladaEm: "2027-01-10T12:00:00Z");
        var concluida = await InserirConsultaAsync(patientId, professionalId,
            "2027-01-11T12:00:00Z", "2027-01-11T12:30:00Z", 30, "completed",
            concluidaEm: "2027-01-11T12:35:00Z");

        // Fora de pé, o intervalo sai da garantia: active_range nasce vazio.
        Assert.Equal("", await LerCampoAsync(
            "SELECT coalesce(active_range::text, '') FROM appointments WHERE id = @id", cancelada));
        Assert.Equal("", await LerCampoAsync(
            "SELECT coalesce(active_range::text, '') FROM appointments WHERE id = @id", concluida));

        // E o horário cancelado pode ser ocupado de novo.
        await InserirConsultaAsync(patientId, professionalId,
            "2027-01-11T11:00:00Z", "2027-01-11T11:30:00Z", 30, "scheduled");
        Assert.Equal(3, await ContarConsultasAsync(professionalId));
    }

    // ── appointments: CHECKs e FKs ───────────────────────────────────────────────

    [Fact]
    public async Task Deve_RejeitarIntervaloInvalido_QuandoFimNaoPosteriorAoInicio()
    {
        var (patientId, professionalId) = await CriarParAsync();

        // Fim == início: o tstzrange '[)' vazio é válido para o tipo, então quem recusa é o
        // CHECK nomeado — fim antes do início nem chega ao CHECK (o tstzrange levanta 22000).
        var falha = await Assert.ThrowsAsync<PostgresException>(() =>
            InserirConsultaAsync(patientId, professionalId,
                "2027-01-11T11:00:00Z", "2027-01-11T11:00:00Z", 30, "scheduled"));

        Assert.Equal(PostgresErrorCodes.CheckViolation, falha.SqlState);
        Assert.Contains("ck_appointments_range", falha.Message);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-30)]
    public async Task Deve_RejeitarDuracaoNaoPositiva_QuandoForaDoCheck(int duracao)
    {
        var (patientId, professionalId) = await CriarParAsync();

        var falha = await Assert.ThrowsAsync<PostgresException>(() =>
            InserirConsultaAsync(patientId, professionalId,
                "2027-01-11T11:00:00Z", "2027-01-11T11:30:00Z", duracao, "scheduled"));

        Assert.Equal(PostgresErrorCodes.CheckViolation, falha.SqlState);
        Assert.Contains("ck_appointments_duration", falha.Message);
    }

    [Fact]
    public async Task Deve_RejeitarStatusForaDaLista_QuandoValorDesconhecido()
    {
        var (patientId, professionalId) = await CriarParAsync();

        var falha = await Assert.ThrowsAsync<PostgresException>(() =>
            InserirConsultaAsync(patientId, professionalId,
                "2027-01-11T11:00:00Z", "2027-01-11T11:30:00Z", 30, "pending"));

        Assert.Equal(PostgresErrorCodes.CheckViolation, falha.SqlState);
        Assert.Contains("ck_appointments_status", falha.Message);
    }

    [Fact]
    public async Task Deve_RejeitarCancelamentoSemAutorEData_QuandoParidadeEstiverIncompleta()
    {
        var (patientId, professionalId) = await CriarParAsync();

        var falha = await Assert.ThrowsAsync<PostgresException>(() =>
            InserirConsultaAsync(patientId, professionalId,
                "2027-01-11T11:00:00Z", "2027-01-11T11:30:00Z", 30, "cancelled"));

        Assert.Equal(PostgresErrorCodes.CheckViolation, falha.SqlState);
        Assert.Contains("ck_appointments_cancellation_pair", falha.Message);
    }

    [Fact]
    public async Task Deve_RejeitarConclusaoSemInstante_QuandoParidadeEstiverIncompleta()
    {
        var (patientId, professionalId) = await CriarParAsync();

        var falha = await Assert.ThrowsAsync<PostgresException>(() =>
            InserirConsultaAsync(patientId, professionalId,
                "2027-01-11T11:00:00Z", "2027-01-11T11:30:00Z", 30, "completed"));

        Assert.Equal(PostgresErrorCodes.CheckViolation, falha.SqlState);
        Assert.Contains("ck_appointments_completed_pair", falha.Message);
    }

    [Fact]
    public async Task Deve_RejeitarConsultaOrfa_QuandoPacienteOuProfissionalNaoExistir()
    {
        var (patientId, professionalId) = await CriarParAsync();

        var semPaciente = await Assert.ThrowsAsync<PostgresException>(() =>
            InserirConsultaAsync(Guid.NewGuid(), professionalId,
                "2027-01-11T11:00:00Z", "2027-01-11T11:30:00Z", 30, "scheduled"));
        Assert.Equal(PostgresErrorCodes.ForeignKeyViolation, semPaciente.SqlState);
        Assert.Contains("fk_appointments_patients", semPaciente.Message);

        var semProfissional = await Assert.ThrowsAsync<PostgresException>(() =>
            InserirConsultaAsync(patientId, Guid.NewGuid(),
                "2027-01-11T12:00:00Z", "2027-01-11T12:30:00Z", 30, "scheduled"));
        Assert.Equal(PostgresErrorCodes.ForeignKeyViolation, semProfissional.SqlState);
        Assert.Contains("fk_appointments_professionals", semProfissional.Message);
    }

    // ── care_links (§2.5) ────────────────────────────────────────────────────────

    [Fact]
    public async Task Deve_AceitarVinculoUnicoDoPar_QuandoParForInseridoUmaVez()
    {
        var (patientId, professionalId) = await CriarParAsync();

        await InserirVinculoAsync(patientId, professionalId);

        Assert.Equal(1, await ContarVinculosAsync(patientId));
    }

    [Fact]
    public async Task Deve_RejeitarSegundoVinculoDoMesmoPar_QuandoParJaExistir()
    {
        var (patientId, professionalId) = await CriarParAsync();
        await InserirVinculoAsync(patientId, professionalId);

        var falha = await Assert.ThrowsAsync<PostgresException>(() =>
            InserirVinculoAsync(patientId, professionalId));

        Assert.Equal(PostgresErrorCodes.UniqueViolation, falha.SqlState); // 23505
        Assert.Contains("ux_care_links_pair", falha.Message);
    }

    [Fact]
    public async Task Deve_RejeitarVinculoOrfao_QuandoPacienteNaoExistir()
    {
        var professionalId = await CriarProfessionalAsync();

        var falha = await Assert.ThrowsAsync<PostgresException>(() =>
            InserirVinculoAsync(Guid.NewGuid(), professionalId));

        Assert.Equal(PostgresErrorCodes.ForeignKeyViolation, falha.SqlState);
        Assert.Contains("fk_care_links_patients", falha.Message);
    }

    // ── índices e extensão ───────────────────────────────────────────────────────

    [Fact]
    public async Task Deve_ExporIndicesDeLeituraEAsExcludesDaAgenda()
    {
        await using var connection = new NpgsqlConnection(_postgres.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            "SELECT indexname FROM pg_indexes WHERE tablename IN ('appointments', 'care_links')",
            connection);

        await using var reader = await command.ExecuteReaderAsync();
        var indices = new List<string>();
        while (await reader.ReadAsync())
            indices.Add(reader.GetString(0));

        Assert.Contains("ix_appointments_professional_starts", indices);
        Assert.Contains("ix_appointments_patient_starts", indices);
        Assert.Contains("ix_appointments_cancelled_by", indices);
        Assert.Contains("ix_care_links_professional", indices);
        // Os índices gist nascem das EXCLUDE e carregam o nome da constraint.
        Assert.Contains("ex_appointments_no_overlap_professional", indices);
        Assert.Contains("ex_appointments_no_overlap_patient", indices);
    }

    [Fact]
    public async Task Deve_TerExtensaoBtreeGist_QuandoSchemaForAplicado()
    {
        await using var connection = new NpgsqlConnection(_postgres.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            "SELECT count(*) FROM pg_extension WHERE extname = 'btree_gist'", connection);

        Assert.Equal(1L, Convert.ToInt64(await command.ExecuteScalarAsync()));
    }

    // ── helpers de insert (SQL puro, parâmetros tipados) ───────────────────────────

    private async Task<(Guid PatientId, Guid ProfessionalId)> CriarParAsync() =>
        (await CriarPatientAsync(), await CriarProfessionalAsync());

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

    private async Task<Guid> CriarPatientAsync()
    {
        var userId = await CriarUsuarioAsync();
        await using var connection = new NpgsqlConnection(_postgres.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            "INSERT INTO patients (id) VALUES (@id)", connection);
        command.Parameters.AddWithValue("id", userId);
        await command.ExecuteNonQueryAsync();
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

    private async Task<Guid> InserirConsultaAsync(
        Guid patientId, Guid professionalId, string inicio, string fim, int duracao, string status,
        Guid? canceladaPor = null, string? canceladaEm = null, string? concluidaEm = null)
    {
        await using var connection = new NpgsqlConnection(_postgres.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            """
            INSERT INTO appointments
                (patient_id, professional_id, starts_at, ends_at, duration_minutes, status,
                 cancelled_by_user_id, cancelled_at, completed_at)
            VALUES (@patient_id, @professional_id, @inicio::timestamptz, @fim::timestamptz,
                    @duracao, @status, @cancelada_por, @cancelada_em::timestamptz, @concluida_em::timestamptz)
            RETURNING id
            """, connection);
        command.Parameters.AddWithValue("patient_id", patientId);
        command.Parameters.AddWithValue("professional_id", professionalId);
        command.Parameters.AddWithValue("inicio", inicio);
        command.Parameters.AddWithValue("fim", fim);
        command.Parameters.AddWithValue("duracao", duracao);
        command.Parameters.AddWithValue("status", status);
        command.Parameters.AddWithValue("cancelada_por", (object?)canceladaPor ?? DBNull.Value);
        command.Parameters.AddWithValue("cancelada_em", (object?)canceladaEm ?? DBNull.Value);
        command.Parameters.AddWithValue("concluida_em", (object?)concluidaEm ?? DBNull.Value);
        var id = await command.ExecuteScalarAsync();
        return (Guid)id!;
    }

    private async Task InserirVinculoAsync(Guid patientId, Guid professionalId)
    {
        await using var connection = new NpgsqlConnection(_postgres.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            """
            INSERT INTO care_links (patient_id, professional_id)
            VALUES (@patient_id, @professional_id)
            """, connection);
        command.Parameters.AddWithValue("patient_id", patientId);
        command.Parameters.AddWithValue("professional_id", professionalId);
        await command.ExecuteNonQueryAsync();
    }

    private async Task<string> LerCampoAsync(string sql, Guid id)
    {
        await using var connection = new NpgsqlConnection(_postgres.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.AddWithValue("id", id);
        return Convert.ToString(await command.ExecuteScalarAsync()) ?? string.Empty;
    }

    private async Task<int> ContarConsultasAsync(Guid professionalId)
    {
        await using var connection = new NpgsqlConnection(_postgres.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            "SELECT count(*) FROM appointments WHERE professional_id = @id", connection);
        command.Parameters.AddWithValue("id", professionalId);
        return Convert.ToInt32(await command.ExecuteScalarAsync());
    }

    private async Task<int> ContarVinculosAsync(Guid patientId)
    {
        await using var connection = new NpgsqlConnection(_postgres.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            "SELECT count(*) FROM care_links WHERE patient_id = @id", connection);
        command.Parameters.AddWithValue("id", patientId);
        return Convert.ToInt32(await command.ExecuteScalarAsync());
    }
}
