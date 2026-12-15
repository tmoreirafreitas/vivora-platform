using Npgsql;

namespace Vivora.IntegrationTests;

/// <summary>
/// Contrato do schema de identidade e notificações da HU-002 (DER §1.1, §1.2, §1.9, §1.10 e §4.1):
/// unicidade de e-mail case-sensitive, CHECK do hash BCrypt e do nome não em branco, âncora de
/// paciente 1:1 com FK RESTRICT, janelas de token, índices parciais e o evento
/// <c>password_recovery</c> acrescentado por esta HU. As asserções rodam SQL puro contra o
/// Postgres real do fixture (ADR-0011): a constraint é a garantia (ADR-0004) e o teste prova que
/// ela existe, traz o nome do DER e recusa exatamente o que viola — o Postgres nomeia a
/// constraint na mensagem, então assertar o nome fixa o contrato no nível do teste.
/// </summary>
[Collection("vivora-api")]
public sealed class IdentitySchemaIntegrationTests
{
    // BCrypt produz hash com 60+ caracteres (ADR-0007); o CHECK do banco é a rede de segurança.
    private static readonly string HashValido = new('h', 60);
    private static readonly string HashCurto = new('h', 59);

    private readonly VivoraPostgresFixture _postgres;

    public IdentitySchemaIntegrationTests(VivoraPostgresFixture postgres) => _postgres = postgres;

    // ── users (§1.1) ───────────────────────────────────────────────────────────────

    [Fact]
    public async Task Deve_RejeitarEmailDuplicado_QuandoSegundoUsuarioForInseridoComOMesmoEmail()
    {
        var email = $"duplicado-{Guid.NewGuid():N}@vivora.test";
        await InserirUsuarioAsync(email);

        var falha = await Assert.ThrowsAsync<PostgresException>(() => InserirUsuarioAsync(email));

        Assert.Equal(PostgresErrorCodes.UniqueViolation, falha.SqlState); // 23505
        Assert.Contains("ux_users_email", falha.Message);
    }

    [Fact]
    public async Task Deve_AceitarEmailsComCasasDiferentes_QuandoUnicidadeForCaseSensitive()
    {
        // Decisão M4 (DER §1.1): a unicidade é case-sensitive — sem citext; a aplicação
        // normaliza em minúsculo antes de gravar. O banco NÃO deve fundir as duas formas.
        var local = $"caso-{Guid.NewGuid():N}@vivora.test";

        await InserirUsuarioAsync(local.ToUpperInvariant());
        await InserirUsuarioAsync(local.ToLowerInvariant());
    }

    [Fact]
    public async Task Deve_RejeitarPasswordHashCurto_QuandoHashTiverMenosDe60Caracteres()
    {
        var falha = await Assert.ThrowsAsync<PostgresException>(
            () => InserirUsuarioAsync($"curto-{Guid.NewGuid():N}@vivora.test", HashCurto));

        Assert.Equal(PostgresErrorCodes.CheckViolation, falha.SqlState); // 23514
        Assert.Contains("ck_users_password_hash_length", falha.Message);
    }

    [Fact]
    public async Task Deve_AceitarPasswordHash_NoLimiteDeSessentaCaracteres()
    {
        // Limite inferior do CHECK: length(password_hash) >= 60 — exatamente 60 é válido.
        await InserirUsuarioAsync($"limite-{Guid.NewGuid():N}@vivora.test", HashValido);
    }

    [Fact]
    public async Task Deve_RejeitarFullNameEmBranco_QuandoNomeForVazioOuApenasEspacos()
    {
        var vazia = await Assert.ThrowsAsync<PostgresException>(
            () => InserirUsuarioAsync($"vazio-{Guid.NewGuid():N}@vivora.test", fullName: string.Empty));
        Assert.Equal(PostgresErrorCodes.CheckViolation, vazia.SqlState);
        Assert.Contains("ck_users_full_name_not_blank", vazia.Message);

        var espacos = await Assert.ThrowsAsync<PostgresException>(
            () => InserirUsuarioAsync($"espacos-{Guid.NewGuid():N}@vivora.test", fullName: "   "));
        Assert.Equal(PostgresErrorCodes.CheckViolation, espacos.SqlState);
        Assert.Contains("ck_users_full_name_not_blank", espacos.Message);
    }

    // ── patients (§1.2) ────────────────────────────────────────────────────────────

    [Fact]
    public async Task Deve_RejeitarPatientOrfao_QuandoIdNaoCorresponderAUser()
    {
        var falha = await Assert.ThrowsAsync<PostgresException>(() => InserirPatientAsync(Guid.NewGuid()));

        Assert.Equal(PostgresErrorCodes.ForeignKeyViolation, falha.SqlState); // 23503
        Assert.Contains("fk_patients_users", falha.Message);
    }

    [Fact]
    public async Task Deve_RestringirExclusaoDeUser_QuandoPatientExistir()
    {
        var userId = await CriarUsuarioAsync();
        await InserirPatientAsync(userId);

        var falha = await Assert.ThrowsAsync<PostgresException>(
            () => ExecutarAsync($"DELETE FROM users WHERE id = '{userId}'"));

        Assert.Equal(PostgresErrorCodes.ForeignKeyViolation, falha.SqlState);
        Assert.Contains("fk_patients_users", falha.Message);
    }

    // ── refresh_tokens (§1.9) ──────────────────────────────────────────────────────

    [Fact]
    public async Task Deve_RejeitarJanelaInvalida_QuandoExpiresAtForIgualOuMenorQueIssuedAt()
    {
        var userId = await CriarUsuarioAsync();
        var agora = DateTimeOffset.UtcNow;

        var igual = await Assert.ThrowsAsync<PostgresException>(() =>
            InserirRefreshTokenAsync(userId, $"hash-{Guid.NewGuid():N}", agora, agora));
        Assert.Equal(PostgresErrorCodes.CheckViolation, igual.SqlState);
        Assert.Contains("ck_refresh_tokens_window", igual.Message);

        var menor = await Assert.ThrowsAsync<PostgresException>(() =>
            InserirRefreshTokenAsync(userId, $"hash-{Guid.NewGuid():N}", agora, agora.AddMinutes(-1)));
        Assert.Equal(PostgresErrorCodes.CheckViolation, menor.SqlState);
        Assert.Contains("ck_refresh_tokens_window", menor.Message);
    }

    [Fact]
    public async Task Deve_RejeitarTokenHashDuplicado_QuandoDoisRefreshTokensForemInseridosComOMesmoHash()
    {
        var userId = await CriarUsuarioAsync();
        var tokenHash = $"hash-{Guid.NewGuid():N}";
        var agora = DateTimeOffset.UtcNow;

        await InserirRefreshTokenAsync(userId, tokenHash, agora, agora.AddDays(7));

        var falha = await Assert.ThrowsAsync<PostgresException>(() =>
            InserirRefreshTokenAsync(userId, tokenHash, agora, agora.AddDays(7)));

        Assert.Equal(PostgresErrorCodes.UniqueViolation, falha.SqlState);
        Assert.Contains("ux_refresh_tokens_token_hash", falha.Message);
    }

    // ── password_reset_tokens (§1.10) ──────────────────────────────────────────────

    [Fact]
    public async Task Deve_RejeitarJanelaInvalida_QuandoExpiresAtForIgualOuMenorQueCreatedAt()
    {
        var userId = await CriarUsuarioAsync();
        var agora = DateTimeOffset.UtcNow;

        var igual = await Assert.ThrowsAsync<PostgresException>(() =>
            InserirPasswordResetTokenAsync(userId, $"hash-{Guid.NewGuid():N}", agora, agora));
        Assert.Equal(PostgresErrorCodes.CheckViolation, igual.SqlState);
        Assert.Contains("ck_password_reset_tokens_window", igual.Message);

        var menor = await Assert.ThrowsAsync<PostgresException>(() =>
            InserirPasswordResetTokenAsync(userId, $"hash-{Guid.NewGuid():N}", agora, agora.AddMinutes(-1)));
        Assert.Equal(PostgresErrorCodes.CheckViolation, menor.SqlState);
        Assert.Contains("ck_password_reset_tokens_window", menor.Message);
    }

    [Fact]
    public async Task Deve_RejeitarTokenHashDuplicado_QuandoDoisPasswordResetTokensForemInseridosComOMesmoHash()
    {
        var userId = await CriarUsuarioAsync();
        var tokenHash = $"hash-{Guid.NewGuid():N}";
        var agora = DateTimeOffset.UtcNow;

        await InserirPasswordResetTokenAsync(userId, tokenHash, agora, agora.AddHours(1));

        var falha = await Assert.ThrowsAsync<PostgresException>(() =>
            InserirPasswordResetTokenAsync(userId, tokenHash, agora, agora.AddHours(1)));

        Assert.Equal(PostgresErrorCodes.UniqueViolation, falha.SqlState);
        Assert.Contains("ux_password_reset_tokens_token_hash", falha.Message);
    }

    [Fact]
    public async Task Deve_TerIndiceParcialOpen_QuandoSchemaDePasswordResetTokensForCriado()
    {
        await using var connection = new NpgsqlConnection(_postgres.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            """
            SELECT indexdef
              FROM pg_indexes
             WHERE schemaname = 'public'
               AND indexname = 'ix_password_reset_tokens_open'
            """, connection);
        var indexDef = await command.ExecuteScalarAsync() as string;

        Assert.NotNull(indexDef);
        Assert.Contains("used_at IS NULL", indexDef); // parcial: só tokens ainda não consumidos
    }

    // ── notifications (§4.1 — versão HU-002) ───────────────────────────────────────

    /// <summary>
    /// Outbox com payload (Fase 4 — decisão do par sobre ADR-0007 item 6): o valor de uso
    /// único do link de recuperação NÃO pode viver na tabela de tokens (só hash — contrato
    /// do DER §1.10) nem em memória volátil (o worker sobrevive a reinício). A capacidade
    /// transita na MESMA linha da notificação — snapshot de conteúdo do outbox (ADR-0009
    /// item 1/9) — com expiração ownada pelo token (≤30min) e limpeza no envio. A coluna é
    /// nullable: eventos de central/lembrete não carregam capacidade.
    /// </summary>
    [Fact]
    public async Task Deve_TerColunaPayloadNulleable_QuandoSchemaDeNotificationsForCriado()
    {
        await using var connection = new NpgsqlConnection(_postgres.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            """
            SELECT data_type, is_nullable
              FROM information_schema.columns
             WHERE table_schema = 'public'
               AND table_name = 'notifications'
               AND column_name = 'payload'
            """, connection);
        await using var leitor = await command.ExecuteReaderAsync();

        Assert.True(await leitor.ReadAsync(), "coluna payload ausente em notifications");
        Assert.Equal("character varying", leitor.GetString(0)); // limite 256 — capacidade opaca de ~43 chars
        Assert.Equal("YES", leitor.GetString(1));
    }

    [Fact]
    public async Task Deve_RejeitarEventoDesconhecido_QuandoEventNaoEstiverNaListaPermitida()
    {
        var userId = await CriarUsuarioAsync();

        var falha = await Assert.ThrowsAsync<PostgresException>(
            () => InserirNotificacaoAsync(userId, evento: "appointment_inventado"));

        Assert.Equal(PostgresErrorCodes.CheckViolation, falha.SqlState);
        Assert.Contains("ck_notifications_event", falha.Message);
    }

    [Fact]
    public async Task Deve_AceitarEventoPasswordRecovery_QuandoNotificacaoForInseridaPelaHu002()
    {
        // Gap do DER sanado por HU-002: a recuperação de acesso passa a gerar notificação
        // (ADR-0007/ADR-0009); o valor entra no CHECK ck_notifications_event nesta migration.
        var userId = await CriarUsuarioAsync();

        await InserirNotificacaoAsync(userId, evento: "password_recovery");

        await using var connection = new NpgsqlConnection(_postgres.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            """
            SELECT count(*)
              FROM notifications
             WHERE recipient_user_id = @userId
               AND event = 'password_recovery'
            """, connection);
        command.Parameters.AddWithValue("userId", userId);

        Assert.Equal(1L, Convert.ToInt64(await command.ExecuteScalarAsync()));
    }

    [Fact]
    public async Task Deve_RejeitarCanalInvalido_QuandoChannelNaoForInboxOuEmail()
    {
        var userId = await CriarUsuarioAsync();

        var falha = await Assert.ThrowsAsync<PostgresException>(
            () => InserirNotificacaoAsync(userId, evento: "appointment_created", canal: "sms"));

        Assert.Equal(PostgresErrorCodes.CheckViolation, falha.SqlState);
        Assert.Contains("ck_notifications_channel", falha.Message);
    }

    [Fact]
    public async Task Deve_RejeitarDeliveryStatusInvalido_QuandoStatusNaoEstiverNaListaPermitida()
    {
        var userId = await CriarUsuarioAsync();

        var falha = await Assert.ThrowsAsync<PostgresException>(
            () => InserirNotificacaoAsync(userId, evento: "appointment_created", deliveryStatus: "enviado"));

        Assert.Equal(PostgresErrorCodes.CheckViolation, falha.SqlState);
        Assert.Contains("ck_notifications_delivery_status", falha.Message);
    }

    [Fact]
    public async Task Deve_RejeitarDeliveryAttemptsNegativo_QuandoTentativasForemMenorQueZero()
    {
        var userId = await CriarUsuarioAsync();

        var falha = await Assert.ThrowsAsync<PostgresException>(
            () => InserirNotificacaoAsync(userId, evento: "appointment_created", deliveryAttempts: -1));

        Assert.Equal(PostgresErrorCodes.CheckViolation, falha.SqlState);
        Assert.Contains("ck_notifications_attempts_non_negative", falha.Message);
    }

    [Fact]
    public async Task Deve_TerIndicesDaCentralEPendencia_QuandoSchemaDeNotificationsForCriado()
    {
        await using var connection = new NpgsqlConnection(_postgres.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            """
            SELECT indexname, indexdef
              FROM pg_indexes
             WHERE schemaname = 'public'
               AND indexname IN ('ix_notifications_recipient_created',
                                 'ix_notifications_pending',
                                 'ix_notifications_unread')
            """, connection);

        var indices = new Dictionary<string, string>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            indices[reader.GetString(0)] = reader.GetString(1);
        }

        Assert.True(
            indices.TryGetValue("ix_notifications_recipient_created", out var central),
            "índice da central ausente");
        Assert.Contains("created_at DESC", central);

        Assert.True(
            indices.TryGetValue("ix_notifications_pending", out var pendentes),
            "índice da fila de pendências ausente");
        Assert.Contains("delivery_status", pendentes);
        Assert.Contains("pending", pendentes);
        Assert.Contains("failed", pendentes);

        Assert.True(
            indices.TryGetValue("ix_notifications_unread", out var naoLidas),
            "índice de não lidas ausente");
        Assert.Contains("read_at IS NULL", naoLidas);
        Assert.Contains("channel", naoLidas);
    }

    // ── helpers de insert (SQL puro, parâmetros tipados) ───────────────────────────

    private async Task InserirUsuarioAsync(string email, string? passwordHash = null, string? fullName = null)
    {
        await using var connection = new NpgsqlConnection(_postgres.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            """
            INSERT INTO users (email, password_hash, full_name)
            VALUES (@email, @password_hash, @full_name)
            """, connection);
        command.Parameters.AddWithValue("email", email);
        command.Parameters.AddWithValue("password_hash", passwordHash ?? HashValido);
        command.Parameters.AddWithValue("full_name", fullName ?? "Paciente da Teste");
        await command.ExecuteNonQueryAsync();
    }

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
        command.Parameters.AddWithValue("full_name", "Paciente da Teste");
        var id = await command.ExecuteScalarAsync();
        return (Guid)id!;
    }

    private async Task InserirPatientAsync(Guid id)
    {
        await using var connection = new NpgsqlConnection(_postgres.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            "INSERT INTO patients (id) VALUES (@id)", connection);
        command.Parameters.AddWithValue("id", id);
        await command.ExecuteNonQueryAsync();
    }

    private async Task InserirRefreshTokenAsync(
        Guid userId, string tokenHash, DateTimeOffset issuedAt, DateTimeOffset expiresAt)
    {
        await using var connection = new NpgsqlConnection(_postgres.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            """
            INSERT INTO refresh_tokens (user_id, token_hash, issued_at, expires_at)
            VALUES (@user_id, @token_hash, @issued_at, @expires_at)
            """, connection);
        command.Parameters.AddWithValue("user_id", userId);
        command.Parameters.AddWithValue("token_hash", tokenHash);
        command.Parameters.AddWithValue("issued_at", issuedAt);
        command.Parameters.AddWithValue("expires_at", expiresAt);
        await command.ExecuteNonQueryAsync();
    }

    private async Task InserirPasswordResetTokenAsync(
        Guid userId, string tokenHash, DateTimeOffset createdAt, DateTimeOffset expiresAt)
    {
        await using var connection = new NpgsqlConnection(_postgres.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            """
            INSERT INTO password_reset_tokens (user_id, token_hash, created_at, expires_at)
            VALUES (@user_id, @token_hash, @created_at, @expires_at)
            """, connection);
        command.Parameters.AddWithValue("user_id", userId);
        command.Parameters.AddWithValue("token_hash", tokenHash);
        command.Parameters.AddWithValue("created_at", createdAt);
        command.Parameters.AddWithValue("expires_at", expiresAt);
        await command.ExecuteNonQueryAsync();
    }

    private async Task InserirNotificacaoAsync(
        Guid recipientUserId,
        string evento,
        string canal = "inbox",
        string deliveryStatus = "pending",
        int deliveryAttempts = 0)
    {
        await using var connection = new NpgsqlConnection(_postgres.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            """
            INSERT INTO notifications (recipient_user_id, event, channel, title,
                                       delivery_status, delivery_attempts)
            VALUES (@recipient_user_id, @event, @channel, @title,
                    @delivery_status, @delivery_attempts)
            """, connection);
        command.Parameters.AddWithValue("recipient_user_id", recipientUserId);
        command.Parameters.AddWithValue("event", evento);
        command.Parameters.AddWithValue("channel", canal);
        command.Parameters.AddWithValue("title", "Título da teste");
        command.Parameters.AddWithValue("delivery_status", deliveryStatus);
        command.Parameters.AddWithValue("delivery_attempts", deliveryAttempts);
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
