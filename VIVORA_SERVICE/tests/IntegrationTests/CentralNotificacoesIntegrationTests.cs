using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Npgsql;

namespace Vivora.IntegrationTests;

/// <summary>
/// HU-011 AC4 — central de notificações na borda HTTP: o dono lista as próprias mensagens de
/// inbox já vencidas em ordem cronológica com lida/não-lida (o lembrete futuro e as linhas de
/// e-mail ficam fora), marca a sua como lida individualmente ou todas de uma vez; visitante e
/// administrador são barrados e a de outro dono nem se distingue da inexistente (404 único).
/// </summary>
[Collection("vivora-api")]
public sealed class CentralNotificacoesIntegrationTests
{
    private const string CadastroProfissionalPath = "/api/profissionais";
    private const string CadastroPacientePath = "/api/identidade/pacientes";
    private const string MinhaDisponibilidadePath = "/api/profissionais/minha-disponibilidade";
    private const string CentralPath = "/api/notificacoes";

    private readonly VivoraPostgresFixture _postgres;

    public CentralNotificacoesIntegrationTests(VivoraPostgresFixture postgres) => _postgres = postgres;

    [Fact]
    public async Task Deve_ListarApenasInboxVencidasDoDono_QuandoCentralForAberta()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var profissional = await CriarProfissionalPublicadoComGradeAsync(client);
        var paciente = await CadastrarPacienteAsync(client, "Paciente Teste");
        Autenticar(client, paciente.AccessToken);
        var consultaId = await AgendarEObterIdAsync(client, profissional.UsuarioId, Local(ProximaSegunda(), 8, 0));

        var lista = await ListarCentralAsync(client);

        // Só a confirmação da central: e-mail não é mensagem da central e o lembrete
        // pré-criado ainda não venceu — nenhum dos dois aparece.
        var item = Assert.Single(lista.Itens);
        Assert.Equal("appointment_created", item.GetProperty("evento").GetString());
        Assert.False(item.GetProperty("lida").GetBoolean());
        Assert.Equal(consultaId, item.GetProperty("consultaId").GetGuid());
        Assert.Contains("Dra. Ana Souza", item.GetProperty("corpo").GetString());

        // Vencido o lembrete (banco adianta o relógio), ele aparece na central.
        await VencerLembreteAsync(consultaId, paciente.UsuarioId);
        var comLembrete = await ListarCentralAsync(client);
        Assert.Equal(2, comLembrete.Total);
        Assert.Contains(comLembrete.Itens,
            i => i.GetProperty("evento").GetString() == "appointment_reminder");
        Assert.DoesNotContain(comLembrete.Itens,
            i => i.GetProperty("evento").GetString() == "appointment_created"
                && i.GetProperty("lida").GetBoolean());
    }

    [Fact]
    public async Task Deve_MarcarComoLidaSomenteAPropria_QuandoPedidoIdentificarNotificacao()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var profissional = await CriarProfissionalPublicadoComGradeAsync(client);
        var paciente = await CadastrarPacienteAsync(client, "Paciente Teste");
        Autenticar(client, paciente.AccessToken);
        _ = await AgendarEObterIdAsync(client, profissional.UsuarioId, Local(ProximaSegunda(), 8, 0));
        var lista = await ListarCentralAsync(client);
        var notificacaoId = lista.Itens[0].GetProperty("id").GetGuid();

        // Outro dono (o profissional) recebe o mesmo 404 da inexistente — sem revelar.
        Autenticar(client, profissional.AccessToken);
        var alheia = await MarcarLidaAsync(client, notificacaoId);
        var inexistente = await MarcarLidaAsync(client, Guid.NewGuid());
        await VerificarErroAsync(alheia, HttpStatusCode.NotFound, "notificacao-nao-encontrada");
        Assert.Equal(HttpStatusCode.NotFound, inexistente.StatusCode);
        Assert.Equal(
            await alheia.Content.ReadAsStringAsync(),
            await inexistente.Content.ReadAsStringAsync());

        // O dono marca e a leitura persiste.
        Autenticar(client, paciente.AccessToken);
        var marcada = await MarcarLidaAsync(client, notificacaoId);
        Assert.Equal(HttpStatusCode.OK, marcada.StatusCode);
        using var corpo = JsonDocument.Parse(await marcada.Content.ReadAsStringAsync());
        Assert.True(corpo.RootElement.GetProperty("lida").GetBoolean());

        // Marcar de novo é idempotente (200, segue lida).
        Assert.Equal(HttpStatusCode.OK, (await MarcarLidaAsync(client, notificacaoId)).StatusCode);
        var depois = await ListarCentralAsync(client);
        Assert.True(depois.Itens[0].GetProperty("lida").GetBoolean());
    }

    [Fact]
    public async Task Deve_MarcarTodasComoLidas_QuandoCentralPedir()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var profissional = await CriarProfissionalPublicadoComGradeAsync(client);
        var paciente = await CadastrarPacienteAsync(client, "Paciente Teste");
        Autenticar(client, paciente.AccessToken);
        _ = await AgendarEObterIdAsync(client, profissional.UsuarioId, Local(ProximaSegunda(), 8, 0));
        _ = await AgendarEObterIdAsync(client, profissional.UsuarioId, Local(ProximaSegunda(), 8, 30));

        var resposta = await client.PostAsync($"{CentralPath}/ler-todas", null);
        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        using var corpo = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        Assert.Equal(2, corpo.RootElement.GetProperty("marcadas").GetInt32());

        var lista = await ListarCentralAsync(client);
        Assert.Equal(2, lista.Total);
        Assert.All(lista.Itens, item => Assert.True(item.GetProperty("lida").GetBoolean()));

        // Nada não lida vencida: a segunda chamada marca zero.
        var repetida = await client.PostAsync($"{CentralPath}/ler-todas", null);
        using var corpoRepetido = JsonDocument.Parse(await repetida.Content.ReadAsStringAsync());
        Assert.Equal(0, corpoRepetido.RootElement.GetProperty("marcadas").GetInt32());
    }

    [Fact]
    public async Task Deve_NegarAcesso_QuandoVisitanteOuAdministradorAbrirCentral()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();

        client.DefaultRequestHeaders.Authorization = null;
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync(CentralPath)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await client.PostAsync($"{CentralPath}/ler-todas", null)).StatusCode);
    }

    [Fact]
    public async Task Deve_RetornarProibido_QuandoAdministradorAbrirCentral()
    {
        var settings = new Dictionary<string, string?>
        {
            ["Admin:Nome"] = "Administradora Teste",
            ["Admin:Email"] = $"admin-{Guid.NewGuid():N}@exemplo.com",
            ["Admin:Senha"] = "senha-admin-123",
        };
        using var factory = new VivoraApiFactory(_postgres.ConnectionString, settings);
        var client = factory.CreateClient();
        var login = await client.PostAsync("/api/identidade/sessoes", new StringContent(
            JsonSerializer.Serialize(new { email = settings["Admin:Email"], senha = settings["Admin:Senha"] }),
            Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        using var payload = JsonDocument.Parse(await login.Content.ReadAsStringAsync());
        Autenticar(client, payload.RootElement.GetProperty("accessToken").GetString()!);

        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(CentralPath)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await client.PostAsync($"{CentralPath}/ler-todas", null)).StatusCode);
    }

    [Fact]
    public async Task Deve_RejeitarPaginacaoInvalida_QuandoParametrosForaDaFaixa()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var paciente = await CadastrarPacienteAsync(client, "Paciente Teste");
        Autenticar(client, paciente.AccessToken);

        await VerificarErroAsync(
            await client.GetAsync($"{CentralPath}?pagina=0"), HttpStatusCode.BadRequest, "paginacao-invalida");
        await VerificarErroAsync(
            await client.GetAsync($"{CentralPath}?tamanhoPagina=101"), HttpStatusCode.BadRequest, "paginacao-invalida");
    }

    // ── helpers ──────────────────────────────────────────────────────────────────

    private sealed record SessaoCapturada(string AccessToken, Guid UsuarioId);

    private sealed record PaginaCentral(int Total, List<JsonElement> Itens);

    private static string Instalante(DateTimeOffset instante) =>
        instante.UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ssZ");

    private static DateOnly ProximaSegunda()
    {
        var hoje = DateOnly.FromDateTime(
            TimeZoneInfo.ConvertTime(DateTime.UtcNow, TimeZoneInfo.FindSystemTimeZoneById("America/Sao_Paulo")));
        var ateSegunda = ((int)DayOfWeek.Monday - (int)hoje.DayOfWeek + 7) % 7;
        return hoje.AddDays(ateSegunda == 0 ? 7 : ateSegunda);
    }

    private static DateTimeOffset Local(DateOnly data, int hora, int minuto) =>
        new(data.ToDateTime(new TimeOnly(hora, minuto)), TimeSpan.FromHours(-3));

    private static void Autenticar(HttpClient client, string accessToken) =>
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", accessToken);

    private static async Task<HttpResponseMessage> MarcarLidaAsync(HttpClient client, Guid notificacaoId) =>
        await client.PostAsync($"{CentralPath}/{notificacaoId}/ler", null);

    private static async Task VerificarErroAsync(HttpResponseMessage resposta, HttpStatusCode esperado, string tipo)
    {
        Assert.Equal(esperado, resposta.StatusCode);
        Assert.Equal("application/problem+json", resposta.Content.Headers.ContentType?.MediaType);
        using var payload = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        Assert.Equal(tipo, payload.RootElement.GetProperty("type").GetString());
    }

    private static async Task<PaginaCentral> ListarCentralAsync(HttpClient client)
    {
        var resposta = await client.GetAsync(CentralPath);
        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        using var payload = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        return new PaginaCentral(
            payload.RootElement.GetProperty("totalRegistros").GetInt32(),
            payload.RootElement.GetProperty("itens").EnumerateArray().Select(item => item.Clone()).ToList());
    }

    private static async Task<HttpResponseMessage> AgendarAsync(
        HttpClient client, Guid professionalId, DateTimeOffset inicio)
    {
        var corpo = JsonSerializer.Serialize(new { inicio = Instalante(inicio) });
        return await client.PostAsync(
            $"/api/profissionais/{professionalId}/consultas",
            new StringContent(corpo, Encoding.UTF8, "application/json"));
    }

    private async Task<Guid> AgendarEObterIdAsync(HttpClient client, Guid professionalId, DateTimeOffset inicio)
    {
        var resposta = await AgendarAsync(client, professionalId, inicio);
        Assert.Equal(HttpStatusCode.Created, resposta.StatusCode);
        using var payload = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        return payload.RootElement.GetProperty("id").GetGuid();
    }

    private async Task VencerLembreteAsync(Guid consultaId, Guid destinatario)
    {
        await using var connection = new NpgsqlConnection(_postgres.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("""
            UPDATE notifications SET scheduled_for = now() - interval '1 minute'
            WHERE appointment_id = @consulta AND event = 'appointment_reminder'
              AND channel = 'inbox' AND recipient_user_id = @destinatario
            """, connection);
        command.Parameters.AddWithValue("consulta", consultaId);
        command.Parameters.AddWithValue("destinatario", destinatario);
        await command.ExecuteNonQueryAsync();
    }

    private async Task<SessaoCapturada> CriarProfissionalPublicadoComGradeAsync(
        HttpClient client, string nome = "Dra. Ana Souza")
    {
        var specialtyId = await BuscarSpecialtyIdPorCodeAsync("cardiology");
        var corpo = JsonSerializer.Serialize(new
        {
            nome,
            email = $"dra-{Guid.NewGuid():N}@exemplo.com",
            senha = "senha-forte-123",
            nomeConselho = "CRM",
            registroConselho = "123456-MS",
            especialidades = new[] { specialtyId },
        });
        var cadastro = await client.PostAsync(
            CadastroProfissionalPath, new StringContent(corpo, Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.Created, cadastro.StatusCode);
        using var payload = JsonDocument.Parse(await cadastro.Content.ReadAsStringAsync());
        var sessao = new SessaoCapturada(
            payload.RootElement.GetProperty("accessToken").GetString()!,
            Guid.Parse(payload.RootElement.GetProperty("usuario").GetProperty("id").GetString()!));

        await using var connection = new NpgsqlConnection(_postgres.ConnectionString);
        await connection.OpenAsync();
        await using var aprovar = new NpgsqlCommand(
            "UPDATE professional_credentialing SET credentialing_status = 'approved' WHERE professional_id = @id",
            connection);
        aprovar.Parameters.AddWithValue("id", sessao.UsuarioId);
        await aprovar.ExecuteNonQueryAsync();
        await using var local = new NpgsqlCommand(
            "INSERT INTO professional_locations (professional_id, city) VALUES (@professional_id, @city)",
            connection);
        local.Parameters.AddWithValue("professional_id", sessao.UsuarioId);
        local.Parameters.AddWithValue("city", "Campo Grande");
        await local.ExecuteNonQueryAsync();

        Autenticar(client, sessao.AccessToken);
        var grade = JsonSerializer.Serialize(new
        {
            duracaoMinutos = 30,
            faixas = new[] { new { diaSemana = 1, inicio = "08:00", fim = "10:00" } },
        });
        var pedido = new HttpRequestMessage(HttpMethod.Put, MinhaDisponibilidadePath)
        {
            Content = new StringContent(grade, Encoding.UTF8, "application/json"),
        };
        Assert.Equal(HttpStatusCode.OK, (await client.SendAsync(pedido)).StatusCode);
        return sessao;
    }

    private static async Task<SessaoCapturada> CadastrarPacienteAsync(HttpClient client, string nome)
    {
        var corpo = JsonSerializer.Serialize(new
        {
            nome,
            email = $"paciente-{Guid.NewGuid():N}@exemplo.com",
            senha = "senha-forte-123",
        });
        var cadastro = await client.PostAsync(
            CadastroPacientePath, new StringContent(corpo, Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.Created, cadastro.StatusCode);
        using var payload = JsonDocument.Parse(await cadastro.Content.ReadAsStringAsync());
        return new SessaoCapturada(
            payload.RootElement.GetProperty("accessToken").GetString()!,
            Guid.Parse(payload.RootElement.GetProperty("usuario").GetProperty("id").GetString()!));
    }

    private async Task<Guid> BuscarSpecialtyIdPorCodeAsync(string code)
    {
        await using var connection = new NpgsqlConnection(_postgres.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            "SELECT id FROM specialties WHERE code = @code", connection);
        command.Parameters.AddWithValue("code", code);
        var id = await command.ExecuteScalarAsync();
        Assert.NotNull(id);
        return (Guid)id!;
    }
}
