using Npgsql;

namespace Vivora.IntegrationTests;

/// <summary>
/// Contrato do schema de profissionais da HU-003 (DER §1.2, §1.3, §1.4, §1.5 e §1.7):
/// âncora professionals 1:1 com users (timezone IANA com default), catálogo de especialidades
/// semeado com o rol inicial aprovado do produto, credenciamento com conselho não vazio e
/// status restrito a (pending, approved, rejected), especialidades do profissional sem par
/// repetido e envios de credenciamento únicos por instante. As asserções rodam SQL puro contra
/// o Postgres real do fixture (ADR-0011) — a constraint é a garantia (ADR-0004) e o Postgres
/// nomeia a constraint na mensagem, então assertar o nome fixa o contrato no nível do teste.
/// Decisão registrada do usuário (2026-12-10): conselho sem unicidade — o mesmo registro pode
/// aparecer em mais de uma conta nesta HU (pendência P2 do DER segue aberta).
/// </summary>
[Collection("vivora-api")]
public sealed class ProfissionaisSchemaIntegrationTests
{
    private static readonly string HashValido = new('h', 60);

    private readonly VivoraPostgresFixture _postgres;

    public ProfissionaisSchemaIntegrationTests(VivoraPostgresFixture postgres) => _postgres = postgres;

    // ── professionals (§1.2) ───────────────────────────────────────────────────────

    [Fact]
    public async Task Deve_RejeitarProfessionalOrfao_QuandoIdNaoCorresponderAUser()
    {
        var falha = await Assert.ThrowsAsync<PostgresException>(() => InserirProfessionalAsync(Guid.NewGuid()));

        Assert.Equal(PostgresErrorCodes.ForeignKeyViolation, falha.SqlState); // 23503
        Assert.Contains("fk_professionals_users", falha.Message);
    }

    [Fact]
    public async Task Deve_RestringirExclusaoDeUser_QuandoProfessionalExistir()
    {
        var userId = await CriarUsuarioAsync();
        await InserirProfessionalAsync(userId);

        var falha = await Assert.ThrowsAsync<PostgresException>(
            () => ExecutarAsync($"DELETE FROM users WHERE id = '{userId}'"));

        Assert.Equal(PostgresErrorCodes.ForeignKeyViolation, falha.SqlState);
        Assert.Contains("fk_professionals_users", falha.Message);
    }

    [Fact]
    public async Task Deve_TerTimezonePadraoAmericaSaoPaulo_QuandoProfessionalForInseridoSemTimezone()
    {
        var userId = await CriarUsuarioAsync();

        await using var connection = new NpgsqlConnection(_postgres.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            "INSERT INTO professionals (id) VALUES (@id) RETURNING timezone", connection);
        command.Parameters.AddWithValue("id", userId);

        var timezone = await command.ExecuteScalarAsync() as string;

        Assert.Equal("America/Sao_Paulo", timezone);
    }

    // ── specialties (§1.3) ─────────────────────────────────────────────────────────

    [Fact]
    public async Task Deve_RejeitarCodigoDuplicadoDeSpecialty_QuandoSegundaLinhaUsarMesmoCode()
    {
        // O catálogo semeado já traz 'cardiology' — a segunda linha com o mesmo code viola
        // ux_specialties_code (o code é a chave estável do seed, DER §1.3).
        var falha = await Assert.ThrowsAsync<PostgresException>(() =>
            InserirSpecialtyAsync("cardiology", "Cardiologia Repetida"));

        Assert.Equal(PostgresErrorCodes.UniqueViolation, falha.SqlState); // 23505
        Assert.Contains("ux_specialties_code", falha.Message);
    }

    [Fact]
    public async Task Deve_TerCatalogoSemeadoComDozeEspecialidades_QuandoMigrationDaHu003ForAplicada()
    {
        // Rol inicial aprovado pelo usuário em 2026-12-10: ampliações futuras entram por
        // migration nova (migration aplicada é imutável), nunca editando esta.
        string[] codesEsperados =
        [
            "cardiology", "dermatology", "endocrinology", "gastroenterology",
            "gynecology_obstetrics", "internal_medicine", "neurology", "ophthalmology",
            "orthopedics", "pediatrics", "psychiatry", "urology",
        ];

        await using var connection = new NpgsqlConnection(_postgres.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            "SELECT code FROM specialties ORDER BY code", connection);

        var codes = new List<string>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
            codes.Add(reader.GetString(0));

        Assert.Equal(codesEsperados, codes);
    }

    // ── professional_credentialing (§1.4) ──────────────────────────────────────────

    [Fact]
    public async Task Deve_RejeitarCredenciamentoComConselhoEmBranco_QuandoNomeOuRegistroForVazio()
    {
        var professionalId = await CriarProfessionalAsync();

        var nomeVazio = await Assert.ThrowsAsync<PostgresException>(() =>
            InserirCredenciamentoAsync(professionalId, councilName: "   "));
        Assert.Equal(PostgresErrorCodes.CheckViolation, nomeVazio.SqlState); // 23514
        Assert.Contains("ck_professional_credentialing_council_not_blank", nomeVazio.Message);
    }

    [Fact]
    public async Task Deve_RejeitarCredenciamentoComRegistroEmBranco_QuandoRegistroForApenasEspacos()
    {
        var professionalId = await CriarProfessionalAsync();

        var falha = await Assert.ThrowsAsync<PostgresException>(() =>
            InserirCredenciamentoAsync(professionalId, councilRegistration: "   "));

        Assert.Equal(PostgresErrorCodes.CheckViolation, falha.SqlState);
        Assert.Contains("ck_professional_credentialing_council_not_blank", falha.Message);
    }

    [Fact]
    public async Task Deve_RejeitarStatusInvalidoDeCredenciamento_QuandoStatusForaDaListaPermitida()
    {
        var professionalId = await CriarProfessionalAsync();

        var falha = await Assert.ThrowsAsync<PostgresException>(() =>
            InserirCredenciamentoAsync(professionalId, status: "em-analise"));

        Assert.Equal(PostgresErrorCodes.CheckViolation, falha.SqlState);
        Assert.Contains("ck_professional_credentialing_status", falha.Message);
    }

    [Fact]
    public async Task Deve_TerStatusPendingPorPadrao_QuandoCredenciamentoForCriadoSemStatus()
    {
        var professionalId = await CriarProfessionalAsync();

        await using var connection = new NpgsqlConnection(_postgres.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            """
            INSERT INTO professional_credentialing (professional_id, council_name, council_registration)
            VALUES (@professional_id, 'CRM', '123456-MS')
            RETURNING credentialing_status
            """, connection);
        command.Parameters.AddWithValue("professional_id", professionalId);

        var status = await command.ExecuteScalarAsync() as string;

        Assert.Equal("pending", status);
    }

    // ── professional_specialties (§1.5) ────────────────────────────────────────────

    [Fact]
    public async Task Deve_RejeitarEspecialidadeDuplicadaParaMesmoProfissional_QuandoParForRepetido()
    {
        var professionalId = await CriarProfessionalAsync();
        var specialtyId = await BuscarSpecialtyIdPorCodeAsync("cardiology");
        await InserirProfessionalSpecialtyAsync(professionalId, specialtyId);

        var falha = await Assert.ThrowsAsync<PostgresException>(() =>
            InserirProfessionalSpecialtyAsync(professionalId, specialtyId));

        Assert.Equal(PostgresErrorCodes.UniqueViolation, falha.SqlState);
    }

    [Fact]
    public async Task Deve_TerIndiceInversoDeBusca_QuandoSchemaDeProfessionalSpecialtiesForCriado()
    {
        // O índice inverso (specialty_id, professional_id) serve à busca da HU-006 (DER §1.5).
        await using var connection = new NpgsqlConnection(_postgres.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            """
            SELECT indexdef
              FROM pg_indexes
             WHERE schemaname = 'public'
               AND indexname = 'ux_professional_specialties_specialty'
            """, connection);
        var indexDef = await command.ExecuteScalarAsync() as string;

        Assert.NotNull(indexDef);
        Assert.Contains("specialty_id", indexDef);
        Assert.Contains("professional_id", indexDef);
    }

    // ── credentialing_submissions (§1.7) ───────────────────────────────────────────

    [Fact]
    public async Task Deve_RejeitarSegundoEnvioNoMesmoInstante_QuandoParProfissionalInstanteForRepetido()
    {
        var professionalId = await CriarProfessionalAsync();
        var instante = DateTimeOffset.UtcNow;
        await InserirEnvioAsync(professionalId, instante);

        var falha = await Assert.ThrowsAsync<PostgresException>(() =>
            InserirEnvioAsync(professionalId, instante));

        Assert.Equal(PostgresErrorCodes.UniqueViolation, falha.SqlState);
        Assert.Contains("ux_credentialing_submissions_once", falha.Message);
    }

    // ── professional_locations (§1.6 — HU-004 local único) ─────────────────────

    [Fact]
    public async Task Deve_RejeitarSegundoLocal_QuandoProfissionalJaTemUm()
    {
        var professionalId = await CriarProfessionalAsync();
        await InserirLocalAsync(professionalId);

        var falha = await Assert.ThrowsAsync<PostgresException>(() =>
            InserirLocalAsync(professionalId));

        Assert.Equal(PostgresErrorCodes.UniqueViolation, falha.SqlState); // 23505
        Assert.Contains("ux_professional_locations_professional", falha.Message);
    }

    [Fact]
    public async Task Deve_RejeitarCidadeEmBranco_QuandoLocalForInseridoSemCidade()
    {
        var professionalId = await CriarProfessionalAsync();

        var falha = await Assert.ThrowsAsync<PostgresException>(() =>
            InserirLocalAsync(professionalId, city: "   "));

        Assert.Equal(PostgresErrorCodes.CheckViolation, falha.SqlState); // 23514
        Assert.Contains("ck_professional_locations_city_not_blank", falha.Message);
    }

    [Fact]
    public async Task Deve_RejeitarLocalOrfao_QuandoProfissionalNaoExistir()
    {
        var falha = await Assert.ThrowsAsync<PostgresException>(() =>
            InserirLocalAsync(Guid.NewGuid()));

        Assert.Equal(PostgresErrorCodes.ForeignKeyViolation, falha.SqlState); // 23503
        Assert.Contains("fk_professional_locations_professionals", falha.Message);
    }

    [Fact]
    public async Task Deve_TerIndiceDeCidade_QuandoSchemaDeProfessionalLocationsForCriado()
    {
        // ix_professional_locations_city (city, region) sustenta o refinamento da busca HU-006.
        await using var connection = new NpgsqlConnection(_postgres.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            """
            SELECT indexdef
              FROM pg_indexes
             WHERE schemaname = 'public'
               AND indexname = 'ix_professional_locations_city'
            """, connection);
        var indexDef = await command.ExecuteScalarAsync() as string;

        Assert.NotNull(indexDef);
        Assert.Contains("city", indexDef);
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
        command.Parameters.AddWithValue("full_name", "Profissional da Teste");
        var id = await command.ExecuteScalarAsync();
        return (Guid)id!;
    }

    private async Task InserirProfessionalAsync(Guid id)
    {
        await using var connection = new NpgsqlConnection(_postgres.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            "INSERT INTO professionals (id) VALUES (@id)", connection);
        command.Parameters.AddWithValue("id", id);
        await command.ExecuteNonQueryAsync();
    }

    private async Task<Guid> CriarProfessionalAsync()
    {
        var userId = await CriarUsuarioAsync();
        await InserirProfessionalAsync(userId);
        return userId;
    }

    private async Task InserirSpecialtyAsync(string code, string name)
    {
        await using var connection = new NpgsqlConnection(_postgres.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            "INSERT INTO specialties (code, name) VALUES (@code, @name)", connection);
        command.Parameters.AddWithValue("code", code);
        command.Parameters.AddWithValue("name", name);
        await command.ExecuteNonQueryAsync();
    }

    private async Task<Guid> BuscarSpecialtyIdPorCodeAsync(string code)
    {
        await using var connection = new NpgsqlConnection(_postgres.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            "SELECT id FROM specialties WHERE code = @code", connection);
        command.Parameters.AddWithValue("code", code);
        var id = await command.ExecuteScalarAsync();
        return (Guid)id!;
    }

    private async Task InserirCredenciamentoAsync(
        Guid professionalId,
        string councilName = "CRM",
        string councilRegistration = "123456-MS",
        string status = "pending")
    {
        await using var connection = new NpgsqlConnection(_postgres.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            """
            INSERT INTO professional_credentialing
                (professional_id, council_name, council_registration, credentialing_status)
            VALUES (@professional_id, @council_name, @council_registration, @status)
            """, connection);
        command.Parameters.AddWithValue("professional_id", professionalId);
        command.Parameters.AddWithValue("council_name", councilName);
        command.Parameters.AddWithValue("council_registration", councilRegistration);
        command.Parameters.AddWithValue("status", status);
        await command.ExecuteNonQueryAsync();
    }

    private async Task InserirProfessionalSpecialtyAsync(Guid professionalId, Guid specialtyId)
    {
        await using var connection = new NpgsqlConnection(_postgres.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            """
            INSERT INTO professional_specialties (professional_id, specialty_id)
            VALUES (@professional_id, @specialty_id)
            """, connection);
        command.Parameters.AddWithValue("professional_id", professionalId);
        command.Parameters.AddWithValue("specialty_id", specialtyId);
        await command.ExecuteNonQueryAsync();
    }

    private async Task InserirEnvioAsync(Guid professionalId, DateTimeOffset submittedAt)
    {
        await using var connection = new NpgsqlConnection(_postgres.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            """
            INSERT INTO credentialing_submissions (professional_id, submitted_at)
            VALUES (@professional_id, @submitted_at)
            """, connection);
        command.Parameters.AddWithValue("professional_id", professionalId);
        command.Parameters.AddWithValue("submitted_at", submittedAt);
        await command.ExecuteNonQueryAsync();
    }

    private async Task InserirLocalAsync(Guid professionalId, string city = "Campo Grande")
    {
        await using var connection = new NpgsqlConnection(_postgres.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            """
            INSERT INTO professional_locations (professional_id, city)
            VALUES (@professional_id, @city)
            """, connection);
        command.Parameters.AddWithValue("professional_id", professionalId);
        command.Parameters.AddWithValue("city", city);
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
