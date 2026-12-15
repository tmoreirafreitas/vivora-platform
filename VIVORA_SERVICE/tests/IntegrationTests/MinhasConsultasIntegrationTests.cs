using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Npgsql;

namespace Vivora.IntegrationTests;

/// <summary>
/// HU-008 AC5 + HU-009 AC3 — a consulta confirmada aparece na lista do paciente: próximas
/// agendadas e canceladas em ordem crescente de início, paginadas na origem (Premissa V), com
/// data, hora e nome do profissional. Só o dono vê a própria lista (dono pelo sub do JWT;
/// visitante 401, outro papel 403); passada e realizada não são "próximas" — histórico é HU-015.
/// </summary>
[Collection("vivora-api")]
public sealed class MinhasConsultasIntegrationTests
{
    private const string CadastroProfissionalPath = "/api/profissionais";
    private const string CadastroPacientePath = "/api/identidade/pacientes";
    private const string MinhaDisponibilidadePath = "/api/profissionais/minha-disponibilidade";
    private const string MinhasConsultasPath = "/api/pacientes/minhas-consultas";

    private readonly VivoraPostgresFixture _postgres;

    public MinhasConsultasIntegrationTests(VivoraPostgresFixture postgres) => _postgres = postgres;

    [Fact]
    public async Task Deve_ListarProximasConsultasEmOrdem_QuandoPacienteTiverAgendado()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var profissional = await CriarProfissionalPublicadoComGradeAsync(client);
        var paciente = await CadastrarPacienteAsync(client);
        Autenticar(client, paciente.AccessToken);
        var segunda = ProximaSegunda();
        // Agendadas fora de ordem de propósito: a lista nasce ordenada pelo início.
        Assert.Equal(HttpStatusCode.Created,
            (await AgendarAsync(client, profissional.UsuarioId, Instalante(Local(segunda, 9, 0)))).StatusCode);
        Assert.Equal(HttpStatusCode.Created,
            (await AgendarAsync(client, profissional.UsuarioId, Instalante(Local(segunda, 8, 0)))).StatusCode);

        var resposta = await client.GetAsync(MinhasConsultasPath);

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        using var payload = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        var raiz = payload.RootElement;
        Assert.Equal(1, raiz.GetProperty("pagina").GetInt32());
        Assert.Equal(10, raiz.GetProperty("tamanhoPagina").GetInt32());
        Assert.Equal(2, raiz.GetProperty("totalRegistros").GetInt32());
        Assert.Equal(1, raiz.GetProperty("totalPaginas").GetInt32());
        Assert.False(raiz.GetProperty("temProximaPagina").GetBoolean());
        Assert.False(raiz.GetProperty("temPaginaAnterior").GetBoolean());

        var itens = raiz.GetProperty("itens").EnumerateArray().ToList();
        Assert.Equal(2, itens.Count);
        Assert.Equal(Local(segunda, 8, 0), itens[0].GetProperty("inicio").GetDateTimeOffset());
        Assert.Equal(Local(segunda, 8, 30), itens[0].GetProperty("fim").GetDateTimeOffset());
        Assert.Equal(Local(segunda, 9, 0), itens[1].GetProperty("inicio").GetDateTimeOffset());
        Assert.All(itens, item =>
        {
            Assert.Equal(profissional.UsuarioId, item.GetProperty("profissionalId").GetGuid());
            Assert.Equal("Dra. Ana Souza", item.GetProperty("profissionalNome").GetString());
            Assert.Equal("scheduled", item.GetProperty("status").GetString());
            Assert.True(Guid.TryParse(item.GetProperty("id").GetString(), out var id) && id != Guid.Empty);
        });
    }

    [Fact]
    public async Task Deve_PaginarMinhasConsultas_QuandoHouverMaisDeUmaPagina()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var profissional = await CriarProfissionalPublicadoComGradeAsync(client);
        var paciente = await CadastrarPacienteAsync(client);
        Autenticar(client, paciente.AccessToken);
        var segunda = ProximaSegunda();
        foreach (var hora in new[] { (8, 0), (8, 30), (9, 0) })
            Assert.Equal(HttpStatusCode.Created,
                (await AgendarAsync(client, profissional.UsuarioId, Instalante(Local(segunda, hora.Item1, hora.Item2)))).StatusCode);

        var primeira = JsonDocument.Parse(
            await (await client.GetAsync($"{MinhasConsultasPath}?pagina=1&tamanhoPagina=2"))
                .Content.ReadAsStringAsync()).RootElement;
        var segundaPagina = JsonDocument.Parse(
            await (await client.GetAsync($"{MinhasConsultasPath}?pagina=2&tamanhoPagina=2"))
                .Content.ReadAsStringAsync()).RootElement;

        Assert.Equal(3, primeira.GetProperty("totalRegistros").GetInt32());
        Assert.Equal(2, primeira.GetProperty("totalPaginas").GetInt32());
        Assert.True(primeira.GetProperty("temProximaPagina").GetBoolean());
        Assert.Equal(2, primeira.GetProperty("itens").GetArrayLength());
        Assert.Equal(1, segundaPagina.GetProperty("itens").GetArrayLength());
        Assert.True(segundaPagina.GetProperty("temPaginaAnterior").GetBoolean());
        Assert.Equal(Local(segunda, 9, 0),
            segundaPagina.GetProperty("itens")[0].GetProperty("inicio").GetDateTimeOffset());
    }

    [Fact]
    public async Task Deve_ExcluirPassadasERealizadasDaLista_QuandoConsultaNaoForProxima()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var profissional = await CriarProfissionalPublicadoComGradeAsync(client);
        var paciente = await CadastrarPacienteAsync(client);
        Autenticar(client, paciente.AccessToken);
        var segunda = ProximaSegunda();

        // Semeadas direto: uma agendada no passado e uma realizada no futuro — nenhuma é próxima.
        await InserirConsultaAsync(paciente.UsuarioId, profissional.UsuarioId,
            "2026-01-12T11:00:00Z", "2026-01-12T11:30:00Z", "scheduled", null, null, null);
        await InserirConsultaAsync(paciente.UsuarioId, profissional.UsuarioId,
            Instalante(Local(segunda, 9, 30)), Instalante(Local(segunda, 10, 0)), "completed",
            null, null, "2026-12-11T12:00:00Z");
        Assert.Equal(HttpStatusCode.Created,
            (await AgendarAsync(client, profissional.UsuarioId, Instalante(Local(segunda, 8, 0)))).StatusCode);

        var resposta = await client.GetAsync(MinhasConsultasPath);

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        using var payload = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        Assert.Equal(1, payload.RootElement.GetProperty("totalRegistros").GetInt32());
        Assert.Equal(Local(segunda, 8, 0),
            payload.RootElement.GetProperty("itens")[0].GetProperty("inicio").GetDateTimeOffset());
    }

    [Fact]
    public async Task Deve_ListarConsultaCanceladaPeloProfissional_QuandoPacienteVeSuasConsultas()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var profissional = await CriarProfissionalPublicadoComGradeAsync(client);
        var paciente = await CadastrarPacienteAsync(client);
        Autenticar(client, paciente.AccessToken);
        var agendamento = await AgendarAsync(
            client, profissional.UsuarioId, Instalante(Local(ProximaSegunda(), 8, 0)));
        Assert.Equal(HttpStatusCode.Created, agendamento.StatusCode);
        using var payloadAgendamento = JsonDocument.Parse(await agendamento.Content.ReadAsStringAsync());
        var consultaId = payloadAgendamento.RootElement.GetProperty("id").GetGuid();

        Autenticar(client, profissional.AccessToken);
        Assert.Equal(HttpStatusCode.OK,
            (await client.PostAsync($"/api/profissionais/minha-agenda/{consultaId}/cancelar", null)).StatusCode);

        Autenticar(client, paciente.AccessToken);
        var resposta = await client.GetAsync(MinhasConsultasPath);

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        using var payload = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        Assert.Equal(1, payload.RootElement.GetProperty("totalRegistros").GetInt32());
        var item = payload.RootElement.GetProperty("itens")[0];
        Assert.Equal(consultaId, item.GetProperty("id").GetGuid());
        Assert.Equal("cancelled", item.GetProperty("status").GetString());
        Assert.Equal("Dra. Ana Souza", item.GetProperty("profissionalNome").GetString());
    }

    [Fact]
    public async Task Deve_RetornarListaVazia_QuandoOutroPacienteConsultar()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var profissional = await CriarProfissionalPublicadoComGradeAsync(client);
        var dono = await CadastrarPacienteAsync(client);
        Autenticar(client, dono.AccessToken);
        Assert.Equal(HttpStatusCode.Created,
            (await AgendarAsync(client, profissional.UsuarioId, Instalante(Local(ProximaSegunda(), 8, 0)))).StatusCode);

        var outro = await CadastrarPacienteAsync(client);
        Autenticar(client, outro.AccessToken);
        var resposta = await client.GetAsync(MinhasConsultasPath);

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        using var payload = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        Assert.Equal(0, payload.RootElement.GetProperty("totalRegistros").GetInt32());
        Assert.Equal(0, payload.RootElement.GetProperty("itens").GetArrayLength());
    }

    [Fact]
    public async Task Deve_RetornarNaoAutorizado_QuandoVisitanteConsultarMinhasConsultas()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();

        var resposta = await client.GetAsync(MinhasConsultasPath);

        Assert.Equal(HttpStatusCode.Unauthorized, resposta.StatusCode);
    }

    [Fact]
    public async Task Deve_RetornarProibido_QuandoProfissionalConsultarMinhasConsultas()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var profissional = await CriarProfissionalAsync(client);
        Autenticar(client, profissional.AccessToken);

        var resposta = await client.GetAsync(MinhasConsultasPath);

        Assert.Equal(HttpStatusCode.Forbidden, resposta.StatusCode);
    }

    [Fact]
    public async Task Deve_RejeitarPaginacaoInvalida_QuandoPaginaOuTamanhoForaDaPremissaV()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var paciente = await CadastrarPacienteAsync(client);
        Autenticar(client, paciente.AccessToken);

        var paginaZero = await client.GetAsync($"{MinhasConsultasPath}?pagina=0&tamanhoPagina=10");
        var tamanhoMaior = await client.GetAsync($"{MinhasConsultasPath}?pagina=1&tamanhoPagina=101");

        await VerificarErroAsync(paginaZero, HttpStatusCode.BadRequest, "paginacao-invalida");
        await VerificarErroAsync(tamanhoMaior, HttpStatusCode.BadRequest, "paginacao-invalida");
    }

    // ── helpers ──────────────────────────────────────────────────────────────────

    private sealed record SessaoCapturada(string AccessToken, Guid UsuarioId);

    private static string Instalante(DateTimeOffset instante) =>
        instante.UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ssZ");

    /// <summary>Segunda-feira estritamente futura no fuso do profissional (America/Sao_Paulo).</summary>
    private static DateOnly ProximaSegunda()
    {
        var hoje = DateOnly.FromDateTime(
            TimeZoneInfo.ConvertTime(DateTime.UtcNow, TimeZoneInfo.FindSystemTimeZoneById("America/Sao_Paulo")));
        var ateSegunda = ((int)DayOfWeek.Monday - (int)hoje.DayOfWeek + 7) % 7;
        return hoje.AddDays(ateSegunda == 0 ? 7 : ateSegunda);
    }

    /// <summary>Meia-noite local (fuso -03 fixo de America/Sao_Paulo) convertida ao instante UTC.</summary>
    private static DateTimeOffset Local(DateOnly data, int hora, int minuto) =>
        new(data.ToDateTime(new TimeOnly(hora, minuto)), TimeSpan.FromHours(-3));

    private static void Autenticar(HttpClient client, string accessToken) =>
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", accessToken);

    private static async Task<HttpResponseMessage> AgendarAsync(
        HttpClient client, Guid professionalId, string inicioIso)
    {
        var corpo = JsonSerializer.Serialize(new { inicio = inicioIso });
        return await client.PostAsync(
            $"/api/profissionais/{professionalId}/consultas",
            new StringContent(corpo, Encoding.UTF8, "application/json"));
    }

    private static async Task<HttpResponseMessage> SalvarGradeAsync(
        HttpClient client, int duracao, (int Dia, string Inicio, string Fim)[] faixas)
    {
        var corpo = JsonSerializer.Serialize(new
        {
            duracaoMinutos = duracao,
            faixas = faixas.Select(f => new { diaSemana = f.Dia, inicio = f.Inicio, fim = f.Fim }),
        });
        var pedido = new HttpRequestMessage(HttpMethod.Put, MinhaDisponibilidadePath)
        {
            Content = new StringContent(corpo, Encoding.UTF8, "application/json"),
        };
        return await client.SendAsync(pedido);
    }

    private static async Task VerificarErroAsync(HttpResponseMessage resposta, HttpStatusCode esperado, string tipo)
    {
        Assert.Equal(esperado, resposta.StatusCode);
        Assert.Equal("application/problem+json", resposta.Content.Headers.ContentType?.MediaType);
        using var payload = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        Assert.Equal(tipo, payload.RootElement.GetProperty("type").GetString());
    }

    private async Task<SessaoCapturada> CriarProfissionalAsync(HttpClient client)
    {
        var specialtyId = await BuscarSpecialtyIdPorCodeAsync("cardiology");
        var corpo = JsonSerializer.Serialize(new
        {
            nome = "Dra. Ana Souza",
            email = $"dra-{Guid.NewGuid():N}@exemplo.com",
            senha = "senha-forte-123",
            nomeConselho = "CRM",
            registroConselho = "123456-MS",
            especialidades = new[] { specialtyId },
        });
        var resposta = await client.PostAsync(
            CadastroProfissionalPath, new StringContent(corpo, Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.Created, resposta.StatusCode);
        using var payload = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        return new SessaoCapturada(
            payload.RootElement.GetProperty("accessToken").GetString()!,
            Guid.Parse(payload.RootElement.GetProperty("usuario").GetProperty("id").GetString()!));
    }

    private async Task<SessaoCapturada> CriarProfissionalPublicadoComGradeAsync(HttpClient client)
    {
        var sessao = await CriarProfissionalAsync(client);
        await AprovarCredenciamentoAsync(sessao.UsuarioId);
        await InserirLocalAsync(sessao.UsuarioId, "Campo Grande");
        Autenticar(client, sessao.AccessToken);
        Assert.Equal(HttpStatusCode.OK,
            (await SalvarGradeAsync(client, 30, [(1, "08:00", "10:00")])).StatusCode);
        return sessao;
    }

    private async Task<SessaoCapturada> CadastrarPacienteAsync(HttpClient client)
    {
        var corpo = JsonSerializer.Serialize(new
        {
            nome = "Paciente Teste",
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

    private async Task InserirConsultaAsync(
        Guid patientId, Guid professionalId, string inicio, string fim, string status,
        string? canceladaPor, string? canceladaEm, string? realizadaEm)
    {
        await using var connection = new NpgsqlConnection(_postgres.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            """
            INSERT INTO appointments
                (patient_id, professional_id, starts_at, ends_at, duration_minutes, status,
                 cancelled_by_user_id, cancelled_at, completed_at)
            VALUES (@patient_id, @professional_id, @inicio::timestamptz, @fim::timestamptz,
                    30, @status, @cancelada_por, @cancelada_em::timestamptz,
                    @realizada_em::timestamptz)
            """, connection);
        command.Parameters.AddWithValue("patient_id", patientId);
        command.Parameters.AddWithValue("professional_id", professionalId);
        command.Parameters.AddWithValue("inicio", inicio);
        command.Parameters.AddWithValue("fim", fim);
        command.Parameters.AddWithValue("status", status);
        command.Parameters.AddWithValue(
            "cancelada_por", canceladaPor is null ? DBNull.Value : Guid.Parse(canceladaPor));
        command.Parameters.AddWithValue("cancelada_em", (object?)canceladaEm ?? DBNull.Value);
        command.Parameters.AddWithValue("realizada_em", (object?)realizadaEm ?? DBNull.Value);
        await command.ExecuteNonQueryAsync();
    }

    private async Task AprovarCredenciamentoAsync(Guid professionalId)
    {
        await using var connection = new NpgsqlConnection(_postgres.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            "UPDATE professional_credentialing SET credentialing_status = 'approved' WHERE professional_id = @id",
            connection);
        command.Parameters.AddWithValue("id", professionalId);
        await command.ExecuteNonQueryAsync();
    }

    private async Task InserirLocalAsync(Guid professionalId, string city)
    {
        await using var connection = new NpgsqlConnection(_postgres.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            "INSERT INTO professional_locations (professional_id, city) VALUES (@professional_id, @city)",
            connection);
        command.Parameters.AddWithValue("professional_id", professionalId);
        command.Parameters.AddWithValue("city", city);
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
        Assert.NotNull(id);
        return (Guid)id!;
    }
}
