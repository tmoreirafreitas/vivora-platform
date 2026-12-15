using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Npgsql;

namespace Vivora.IntegrationTests;

/// <summary>
/// HU-009 AC1 — a agenda do profissional: consultas futuras de qualquer status (agendada,
/// cancelada, realizada) em ordem crescente de início, paginadas na origem (Premissa V), com
/// paciente, horário e status. Só o dono vê a própria agenda (dono pelo sub do JWT; visitante
/// 401, outro papel 403); passada e consulta de outro profissional ficam fora.
/// </summary>
[Collection("vivora-api")]
public sealed class MinhaAgendaIntegrationTests
{
    private const string CadastroProfissionalPath = "/api/profissionais";
    private const string CadastroPacientePath = "/api/identidade/pacientes";
    private const string MinhaDisponibilidadePath = "/api/profissionais/minha-disponibilidade";
    private const string MinhaAgendaPath = "/api/profissionais/minha-agenda";

    private readonly VivoraPostgresFixture _postgres;

    public MinhaAgendaIntegrationTests(VivoraPostgresFixture postgres) => _postgres = postgres;

    [Fact]
    public async Task Deve_ListarAgendaFuturaEmOrdemComPacienteEStatus_QuandoProfissionalTemConsultas()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var profissional = await CriarProfissionalPublicadoComGradeAsync(client);
        var pacienteA = await CadastrarPacienteAsync(client, "Paciente A");
        var pacienteB = await CadastrarPacienteAsync(client, "Paciente B");
        var segunda = ProximaSegunda();
        await AgendarComoAsync(client, pacienteB, profissional.UsuarioId, Local(segunda, 9, 0));
        await AgendarComoAsync(client, pacienteA, profissional.UsuarioId, Local(segunda, 8, 0));
        await InserirConsultaAsync(
            pacienteA.UsuarioId, profissional.UsuarioId, Local(segunda, 8, 30),
            "completed", canceladaPor: null, canceladaEm: null, realizadaEm: InstalanteEmUtc());
        await InserirConsultaAsync(
            pacienteB.UsuarioId, profissional.UsuarioId, Local(segunda, 9, 30),
            "cancelled", pacienteB.UsuarioId, InstalanteEmUtc(), realizadaEm: null);
        await InserirConsultaAsync(
            pacienteA.UsuarioId, profissional.UsuarioId,
            new DateTimeOffset(2026, 1, 12, 11, 0, 0, TimeSpan.Zero),
            "scheduled", canceladaPor: null, canceladaEm: null, realizadaEm: null);

        Autenticar(client, profissional.AccessToken);
        var resposta = await client.GetAsync(MinhaAgendaPath);

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        using var payload = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        var raiz = payload.RootElement;
        Assert.Equal(1, raiz.GetProperty("pagina").GetInt32());
        Assert.Equal(10, raiz.GetProperty("tamanhoPagina").GetInt32());
        Assert.Equal(4, raiz.GetProperty("totalRegistros").GetInt32());
        Assert.Equal(1, raiz.GetProperty("totalPaginas").GetInt32());
        Assert.False(raiz.GetProperty("temProximaPagina").GetBoolean());

        var itens = raiz.GetProperty("itens").EnumerateArray().ToList();
        Assert.Equal(4, itens.Count);
        ConferirItem(itens[0], pacienteA, Local(segunda, 8, 0), "scheduled");
        ConferirItem(itens[1], pacienteA, Local(segunda, 8, 30), "completed");
        ConferirItem(itens[2], pacienteB, Local(segunda, 9, 0), "scheduled");
        ConferirItem(itens[3], pacienteB, Local(segunda, 9, 30), "cancelled");
        Assert.All(itens, item =>
        {
            Assert.False(item.TryGetProperty("pacienteEmail", out _));
            Assert.False(item.TryGetProperty("email", out _));
        });
    }

    [Fact]
    public async Task Deve_PaginarMinhaAgenda_QuandoHouverMaisDeUmaPagina()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var profissional = await CriarProfissionalPublicadoComGradeAsync(client);
        var paciente = await CadastrarPacienteAsync(client, "Paciente Teste");
        var segunda = ProximaSegunda();
        foreach (var hora in new[] { (8, 0), (8, 30), (9, 0) })
            await AgendarComoAsync(client, paciente, profissional.UsuarioId, Local(segunda, hora.Item1, hora.Item2));

        Autenticar(client, profissional.AccessToken);
        var primeira = JsonDocument.Parse(
            await (await client.GetAsync($"{MinhaAgendaPath}?pagina=1&tamanhoPagina=2"))
                .Content.ReadAsStringAsync()).RootElement;
        var segundaPagina = JsonDocument.Parse(
            await (await client.GetAsync($"{MinhaAgendaPath}?pagina=2&tamanhoPagina=2"))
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
    public async Task Deve_RetornarListaVazia_QuandoAgendaSoTemConsultaDeOutroProfissional()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var profissional = await CriarProfissionalPublicadoComGradeAsync(client);
        var outro = await CriarProfissionalAsync(client);
        var paciente = await CadastrarPacienteAsync(client, "Paciente Teste");
        await InserirConsultaAsync(
            paciente.UsuarioId, outro.UsuarioId, Local(ProximaSegunda().AddDays(7), 8, 0),
            "scheduled", canceladaPor: null, canceladaEm: null, realizadaEm: null);

        Autenticar(client, profissional.AccessToken);
        var resposta = await client.GetAsync(MinhaAgendaPath);

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        using var payload = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        Assert.Equal(0, payload.RootElement.GetProperty("totalRegistros").GetInt32());
        Assert.Equal(0, payload.RootElement.GetProperty("itens").GetArrayLength());
    }

    [Fact]
    public async Task Deve_RetornarNaoAutorizado_QuandoVisitanteConsultarAgenda()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();

        var resposta = await client.GetAsync(MinhaAgendaPath);

        Assert.Equal(HttpStatusCode.Unauthorized, resposta.StatusCode);
    }

    [Fact]
    public async Task Deve_RetornarProibido_QuandoPacienteConsultarAgenda()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var paciente = await CadastrarPacienteAsync(client, "Paciente Teste");
        Autenticar(client, paciente.AccessToken);

        var resposta = await client.GetAsync(MinhaAgendaPath);

        Assert.Equal(HttpStatusCode.Forbidden, resposta.StatusCode);
    }

    [Fact]
    public async Task Deve_RejeitarPaginacaoInvalida_QuandoPaginaOuTamanhoForaDaPremissaV()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var profissional = await CriarProfissionalAsync(client);
        Autenticar(client, profissional.AccessToken);

        var paginaZero = await client.GetAsync($"{MinhaAgendaPath}?pagina=0&tamanhoPagina=10");
        var tamanhoMaior = await client.GetAsync($"{MinhaAgendaPath}?pagina=1&tamanhoPagina=101");

        await VerificarErroAsync(paginaZero, HttpStatusCode.BadRequest, "paginacao-invalida");
        await VerificarErroAsync(tamanhoMaior, HttpStatusCode.BadRequest, "paginacao-invalida");
    }

    // ── helpers ────────────────────────────────────────────────────────────────────

    private sealed record SessaoCapturada(string AccessToken, Guid UsuarioId, string Nome);

    private static void ConferirItem(
        JsonElement item, SessaoCapturada paciente, DateTimeOffset inicio, string status)
    {
        Assert.Equal(paciente.UsuarioId, item.GetProperty("pacienteId").GetGuid());
        Assert.Equal(paciente.Nome, item.GetProperty("pacienteNome").GetString());
        Assert.Equal(inicio, item.GetProperty("inicio").GetDateTimeOffset());
        Assert.Equal(inicio.AddMinutes(30), item.GetProperty("fim").GetDateTimeOffset());
        Assert.Equal(status, item.GetProperty("status").GetString());
        Assert.True(Guid.TryParse(item.GetProperty("id").GetString(), out var id) && id != Guid.Empty);
    }

    private static string Instalante(DateTimeOffset instante) =>
        instante.UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ssZ");

    private static string InstalanteEmUtc() =>
        DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ");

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

    private async Task AgendarComoAsync(
        HttpClient client, SessaoCapturada paciente, Guid professionalId, DateTimeOffset inicio)
    {
        Autenticar(client, paciente.AccessToken);
        var corpo = JsonSerializer.Serialize(new { inicio = Instalante(inicio) });
        var resposta = await client.PostAsync(
            $"/api/profissionais/{professionalId}/consultas",
            new StringContent(corpo, Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.Created, resposta.StatusCode);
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
        var usuario = payload.RootElement.GetProperty("usuario");
        return new SessaoCapturada(
            payload.RootElement.GetProperty("accessToken").GetString()!,
            Guid.Parse(usuario.GetProperty("id").GetString()!),
            usuario.GetProperty("nome").GetString()!);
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

    private async Task<SessaoCapturada> CadastrarPacienteAsync(HttpClient client, string nome)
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
        var usuario = payload.RootElement.GetProperty("usuario");
        return new SessaoCapturada(
            payload.RootElement.GetProperty("accessToken").GetString()!,
            Guid.Parse(usuario.GetProperty("id").GetString()!),
            usuario.GetProperty("nome").GetString()!);
    }

    private async Task InserirConsultaAsync(
        Guid patientId, Guid professionalId, DateTimeOffset inicio, string status,
        Guid? canceladaPor, string? canceladaEm, string? realizadaEm)
    {
        await using var connection = new NpgsqlConnection(_postgres.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            """
            INSERT INTO appointments
                (patient_id, professional_id, starts_at, ends_at, duration_minutes, status,
                 cancelled_by_user_id, cancelled_at, completed_at)
            VALUES (@patient_id, @professional_id, @inicio::timestamptz,
                    (@inicio::timestamptz + interval '30 minutes'),
                    30, @status, @cancelada_por, @cancelada_em::timestamptz,
                    @realizada_em::timestamptz)
            """, connection);
        command.Parameters.AddWithValue("patient_id", patientId);
        command.Parameters.AddWithValue("professional_id", professionalId);
        command.Parameters.AddWithValue("inicio", Instalante(inicio));
        command.Parameters.AddWithValue("status", status);
        command.Parameters.AddWithValue("cancelada_por", (object?)canceladaPor ?? DBNull.Value);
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
