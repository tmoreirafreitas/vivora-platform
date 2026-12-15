using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Npgsql;

namespace Vivora.IntegrationTests;

/// <summary>
/// HU-012 AC3/AC4 — ler e editar o registro: o autor lê o que escreveu e a edição atualiza o
/// conteúdo no lugar (só a versão atual existe); outro profissional — sem vínculo com aquela
/// consulta — recebe o mesmo 404 de inexistente ao abrir ou editar. Consulta ainda não
/// realizada devolve 409 tipado ao abrir; sem registro, 404 próprio. Visitante 401 e papel
/// paciente 403.
/// </summary>
[Collection("vivora-api")]
public sealed class RegistroAtendimentoEdicaoIntegrationTests
{
    private const string CadastroProfissionalPath = "/api/profissionais";
    private const string CadastroPacientePath = "/api/identidade/pacientes";
    private const string MinhaDisponibilidadePath = "/api/profissionais/minha-disponibilidade";
    private const string MinhaAgendaPath = "/api/profissionais/minha-agenda";

    private readonly VivoraPostgresFixture _postgres;

    public RegistroAtendimentoEdicaoIntegrationTests(VivoraPostgresFixture postgres) => _postgres = postgres;

    [Fact]
    public async Task Deve_LerRegistroQueEscreveu_QuandoAutorAbre()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var profissional = await CriarProfissionalPublicadoComGradeAsync(client);
        var paciente = await CadastrarPacienteAsync(client);
        var consultaId = await CriarConsultaRealizadaComoDonoAsync(client, paciente, profissional);
        Autenticar(client, profissional.AccessToken);
        Assert.Equal(HttpStatusCode.Created,
            (await client.PostAsync(RegistroPath(consultaId), CorpoConteudo("Texto registrado."))).StatusCode);

        var resposta = await client.GetAsync(RegistroPath(consultaId));

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        using var payload = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        Assert.Equal(consultaId, payload.RootElement.GetProperty("consultaId").GetGuid());
        Assert.Equal("Texto registrado.", payload.RootElement.GetProperty("conteudo").GetString());
    }

    [Fact]
    public async Task Deve_AtualizarConteudo_QuandoAutorEditaELeNovamente()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var profissional = await CriarProfissionalPublicadoComGradeAsync(client);
        var paciente = await CadastrarPacienteAsync(client);
        var consultaId = await CriarConsultaRealizadaComoDonoAsync(client, paciente, profissional);
        Autenticar(client, profissional.AccessToken);
        Assert.Equal(HttpStatusCode.Created,
            (await client.PostAsync(RegistroPath(consultaId), CorpoConteudo("Texto original."))).StatusCode);

        var resposta = await client.PutAsync(
            RegistroPath(consultaId), CorpoConteudo("  Texto editado pelo autor.  "));

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        using var payload = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        Assert.Equal("Texto editado pelo autor.", payload.RootElement.GetProperty("conteudo").GetString());
        Assert.Equal("Texto editado pelo autor.", await LerConteudoAsync(consultaId));

        var releitura = await client.GetAsync(RegistroPath(consultaId));
        Assert.Equal(HttpStatusCode.OK, releitura.StatusCode);
        using var payloadReleitura = JsonDocument.Parse(await releitura.Content.ReadAsStringAsync());
        Assert.Equal("Texto editado pelo autor.", payloadReleitura.RootElement.GetProperty("conteudo").GetString());
    }

    [Fact]
    public async Task Deve_RetornarNaoEncontrado_QuandoAbreConsultaSemRegistro()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var profissional = await CriarProfissionalPublicadoComGradeAsync(client);
        var paciente = await CadastrarPacienteAsync(client);
        var consultaId = await CriarConsultaRealizadaComoDonoAsync(client, paciente, profissional);

        Autenticar(client, profissional.AccessToken);
        var resposta = await client.GetAsync(RegistroPath(consultaId));

        await VerificarErroAsync(resposta, HttpStatusCode.NotFound, "registro-nao-encontrado");
    }

    [Fact]
    public async Task Deve_RetornarNaoEncontrado_QuandoEditaConsultaSemRegistro()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var profissional = await CriarProfissionalPublicadoComGradeAsync(client);
        var paciente = await CadastrarPacienteAsync(client);
        var consultaId = await CriarConsultaRealizadaComoDonoAsync(client, paciente, profissional);

        Autenticar(client, profissional.AccessToken);
        var resposta = await client.PutAsync(RegistroPath(consultaId), CorpoConteudo("Texto qualquer."));

        await VerificarErroAsync(resposta, HttpStatusCode.NotFound, "registro-nao-encontrado");
    }

    [Fact]
    public async Task Deve_RejeitarAbertura_QuandoConsultaAindaNaoRealizada()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var profissional = await CriarProfissionalPublicadoComGradeAsync(client);
        var paciente = await CadastrarPacienteAsync(client);
        var consultaId = await AgendarComoAsync(
            client, paciente, profissional.UsuarioId, Local(ProximaSegunda(), 8, 0));

        Autenticar(client, profissional.AccessToken);
        var resposta = await client.GetAsync(RegistroPath(consultaId));

        await VerificarErroAsync(resposta, HttpStatusCode.Conflict, "consulta-nao-realizada");
    }

    [Fact]
    public async Task Deve_RetornarNaoEncontrada_QuandoOutroProfissionalAbreRegistro()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var dono = await CriarProfissionalPublicadoComGradeAsync(client);
        var paciente = await CadastrarPacienteAsync(client);
        var consultaId = await CriarConsultaRealizadaComoDonoAsync(client, paciente, dono);
        Autenticar(client, dono.AccessToken);
        Assert.Equal(HttpStatusCode.Created,
            (await client.PostAsync(RegistroPath(consultaId), CorpoConteudo("Texto do dono."))).StatusCode);
        var outro = await CriarProfissionalPublicadoComGradeAsync(client);

        Autenticar(client, outro.AccessToken);
        var resposta = await client.GetAsync(RegistroPath(consultaId));

        await VerificarErroAsync(resposta, HttpStatusCode.NotFound, "consulta-nao-encontrada");
    }

    [Fact]
    public async Task Deve_RetornarNaoEncontrada_QuandoOutroProfissionalEditaRegistro()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var dono = await CriarProfissionalPublicadoComGradeAsync(client);
        var paciente = await CadastrarPacienteAsync(client);
        var consultaId = await CriarConsultaRealizadaComoDonoAsync(client, paciente, dono);
        Autenticar(client, dono.AccessToken);
        Assert.Equal(HttpStatusCode.Created,
            (await client.PostAsync(RegistroPath(consultaId), CorpoConteudo("Texto do dono."))).StatusCode);
        var outro = await CriarProfissionalPublicadoComGradeAsync(client);

        Autenticar(client, outro.AccessToken);
        var resposta = await client.PutAsync(RegistroPath(consultaId), CorpoConteudo("Texto alheio."));

        await VerificarErroAsync(resposta, HttpStatusCode.NotFound, "consulta-nao-encontrada");
        Assert.Equal("Texto do dono.", await LerConteudoAsync(consultaId));
    }

    [Fact]
    public async Task Deve_RejeitarEdicaoEmBranco_QuandoAutorTentaSalvarVazio()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var profissional = await CriarProfissionalPublicadoComGradeAsync(client);
        var paciente = await CadastrarPacienteAsync(client);
        var consultaId = await CriarConsultaRealizadaComoDonoAsync(client, paciente, profissional);
        Autenticar(client, profissional.AccessToken);
        Assert.Equal(HttpStatusCode.Created,
            (await client.PostAsync(RegistroPath(consultaId), CorpoConteudo("Texto válido."))).StatusCode);

        var resposta = await client.PutAsync(RegistroPath(consultaId), CorpoConteudo("   "));

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
        Assert.Equal("Texto válido.", await LerConteudoAsync(consultaId));
    }

    [Fact]
    public async Task Deve_RetornarNaoAutorizado_QuandoVisitanteAbreRegistro()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();

        var resposta = await client.GetAsync(RegistroPath(Guid.CreateVersion7()));

        Assert.Equal(HttpStatusCode.Unauthorized, resposta.StatusCode);
    }

    [Fact]
    public async Task Deve_RetornarProibido_QuandoPacienteAbreRegistro()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var profissional = await CriarProfissionalPublicadoComGradeAsync(client);
        var paciente = await CadastrarPacienteAsync(client);
        var consultaId = await CriarConsultaRealizadaComoDonoAsync(client, paciente, profissional);

        Autenticar(client, paciente.AccessToken);
        var resposta = await client.GetAsync(RegistroPath(consultaId));

        Assert.Equal(HttpStatusCode.Forbidden, resposta.StatusCode);
    }

    // ── helpers ────────────────────────────────────────────────────────────────────

    private sealed record SessaoCapturada(string AccessToken, Guid UsuarioId);

    private static string RegistroPath(Guid consultaId) => $"{MinhaAgendaPath}/{consultaId}/registro";

    private static StringContent CorpoConteudo(string conteudo)
    {
        var corpo = JsonSerializer.Serialize(new { conteudo });
        return new StringContent(corpo, Encoding.UTF8, "application/json");
    }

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

    /// <summary>Agenda como paciente e já marca realizada como o dono; o client retorna autenticado como o profissional.</summary>
    private async Task<Guid> CriarConsultaRealizadaComoDonoAsync(
        HttpClient client, SessaoCapturada paciente, SessaoCapturada profissional)
    {
        var consultaId = await AgendarComoAsync(
            client, paciente, profissional.UsuarioId, Local(ProximaSegunda(), 8, 0));
        Autenticar(client, profissional.AccessToken);
        Assert.Equal(HttpStatusCode.OK,
            (await client.PostAsync($"{MinhaAgendaPath}/{consultaId}/marcar-realizada", null)).StatusCode);
        return consultaId;
    }

    private async Task<Guid> AgendarComoAsync(
        HttpClient client, SessaoCapturada paciente, Guid professionalId, DateTimeOffset inicio)
    {
        Autenticar(client, paciente.AccessToken);
        var corpo = JsonSerializer.Serialize(new { inicio = Instalante(inicio) });
        var resposta = await client.PostAsync(
            $"/api/profissionais/{professionalId}/consultas",
            new StringContent(corpo, Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.Created, resposta.StatusCode);
        using var payload = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        return payload.RootElement.GetProperty("id").GetGuid();
    }

    private static async Task VerificarErroAsync(HttpResponseMessage resposta, HttpStatusCode esperado, string tipo)
    {
        Assert.Equal(esperado, resposta.StatusCode);
        Assert.Equal("application/problem+json", resposta.Content.Headers.ContentType?.MediaType);
        using var payload = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        Assert.Equal(tipo, payload.RootElement.GetProperty("type").GetString());
    }

    private async Task<string> LerConteudoAsync(Guid consultaId)
    {
        await using var connection = new NpgsqlConnection(_postgres.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            "SELECT content FROM clinical_notes WHERE appointment_id = @id", connection);
        command.Parameters.AddWithValue("id", consultaId);
        return (string)(await command.ExecuteScalarAsync())!;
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
