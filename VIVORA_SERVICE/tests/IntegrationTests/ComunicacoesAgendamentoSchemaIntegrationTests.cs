using Npgsql;

namespace Vivora.IntegrationTests;

/// <summary>
/// Contrato do schema das comunicações de agendamento (HU-011 — DER §4.1): a notificação carrega
/// a consulta de origem (FK) e a unicidade por evento-consulta-destinatário-canal torna o lembrete
/// idempotente — uma segunda linha do mesmo evento para a mesma consulta é recusada pelo banco,
/// outro canal passa e notificações sem consulta coexistem. SQL puro contra o Postgres real.
/// </summary>
[Collection("vivora-api")]
public sealed class ComunicacoesAgendamentoSchemaIntegrationTests
{
    private static readonly string HashValido = new('h', 60);

    private readonly VivoraPostgresFixture _postgres;

    public ComunicacoesAgendamentoSchemaIntegrationTests(VivoraPostgresFixture postgres) => _postgres = postgres;

    [Fact]
    public async Task Deve_AceitarNotificacaoDeConsulta_QuandoConsultaExiste()
    {
        var (patientId, professionalId, consultaId) = await CriarCenarioAsync();

        var id = await InserirNotificacaoAsync(
            patientId, "appointment_created", "inbox", consultaId, "sent");

        Assert.Equal(patientId.ToString(),
            await LerCampoAsync("SELECT recipient_user_id::text FROM notifications WHERE id = @id", id));
        Assert.Equal(consultaId.ToString(),
            await LerCampoAsync("SELECT appointment_id::text FROM notifications WHERE id = @id", id));
    }

    [Fact]
    public async Task Deve_RejeitarLembreteDuplicado_QuandoMesmoEventoConsultaDestinatarioCanal()
    {
        var (patientId, _, consultaId) = await CriarCenarioAsync();
        await InserirNotificacaoAsync(
            patientId, "appointment_reminder", "email", consultaId, "pending");

        var falha = await Assert.ThrowsAsync<PostgresException>(() =>
            InserirNotificacaoAsync(patientId, "appointment_reminder", "email", consultaId, "pending"));

        Assert.Equal(PostgresErrorCodes.UniqueViolation, falha.SqlState); // 23505
        Assert.Contains("ux_notifications_once_per_event", falha.Message);
    }

    [Fact]
    public async Task Deve_AceitarOutroCanal_QuandoEventoConsultaDestinatarioSeRepete()
    {
        var (patientId, _, consultaId) = await CriarCenarioAsync();
        await InserirNotificacaoAsync(
            patientId, "appointment_reminder", "email", consultaId, "pending");

        await InserirNotificacaoAsync(
            patientId, "appointment_reminder", "inbox", consultaId, "sent");
    }

    [Fact]
    public async Task Deve_AceitarRepeticaoSemConsulta_QuandoNotificacaoNaoTemOrigem()
    {
        var (patientId, _, _) = await CriarCenarioAsync();

        await InserirNotificacaoAsync(patientId, "password_recovery", "email", null, "pending");
        await InserirNotificacaoAsync(patientId, "password_recovery", "email", null, "pending");
    }

    [Fact]
    public async Task Deve_RejeitarNotificacao_QuandoConsultaDeOrigemNaoExiste()
    {
        var (patientId, _, _) = await CriarCenarioAsync();

        var falha = await Assert.ThrowsAsync<PostgresException>(() =>
            InserirNotificacaoAsync(patientId, "appointment_created", "inbox", Guid.NewGuid(), "sent"));

        Assert.Equal(PostgresErrorCodes.ForeignKeyViolation, falha.SqlState); // 23503
        Assert.Contains("fk_notifications_appointments", falha.Message);
    }

    [Fact]
    public async Task Deve_ExporIndicesDaConsulta_QuandoSchemaForConsultado()
    {
        Assert.Equal("ix_notifications_appointment", await LerExistenciaIndiceAsync("ix_notifications_appointment"));
        Assert.Equal("ux_notifications_once_per_event",
            await LerExistenciaIndiceAsync("ux_notifications_once_per_event"));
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
                (patient_id, professional_id, starts_at, ends_at, duration_minutes, status)
            VALUES (@patient_id, @professional_id,
                    '2027-01-11T14:00:00Z'::timestamptz, '2027-01-11T14:30:00Z'::timestamptz,
                    30, 'scheduled')
            RETURNING id
            """, connection);
        command.Parameters.AddWithValue("patient_id", patientId);
        command.Parameters.AddWithValue("professional_id", professionalId);
        return (Guid)(await command.ExecuteScalarAsync())!;
    }

    private async Task<Guid> InserirNotificacaoAsync(
        Guid recipientId, string evento, string canal, Guid? consultaId, string status)
    {
        await using var connection = new NpgsqlConnection(_postgres.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("""
            INSERT INTO notifications
                (recipient_user_id, event, channel, title, appointment_id, scheduled_for, delivery_status)
            VALUES (@recipient_id, @evento, @canal, 'Título da Teste', @consulta_id,
                    '2027-01-10T14:00:00Z'::timestamptz, @status)
            RETURNING id
            """, connection);
        command.Parameters.AddWithValue("recipient_id", recipientId);
        command.Parameters.AddWithValue("evento", evento);
        command.Parameters.AddWithValue("canal", canal);
        command.Parameters.AddWithValue("consulta_id", (object?)consultaId ?? DBNull.Value);
        command.Parameters.AddWithValue("status", status);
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
            "SELECT indexname FROM pg_indexes WHERE tablename = 'notifications' AND indexname = @nome",
            connection);
        command.Parameters.AddWithValue("nome", nomeIndice);
        return Convert.ToString(await command.ExecuteScalarAsync()) ?? string.Empty;
    }
}
