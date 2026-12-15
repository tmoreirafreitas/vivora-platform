using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;

namespace Vivora.IntegrationTests;

/// <summary>
/// HU-012 AC4/AC5 — prontuário do paciente para o profissional: com vínculo, vê os registros
/// de todos os autores em ordem cronológica, cada um identificado pelo autor e pela consulta
/// de origem; sem vínculo (ou paciente inexistente), o mesmo 404 tipado. A leitura das
/// consultas realizadas ainda sem registro (só as próprias) alimenta a tela de registro.
/// Visitante 401 e papel paciente 403.
/// </summary>
[Collection("vivora-api")]
public sealed class ProntuarioIntegrationTests
{

    private readonly VivoraPostgresFixture _postgres;

    public ProntuarioIntegrationTests(VivoraPostgresFixture postgres) => _postgres = postgres;

    [Fact]
    public async Task Deve_ListarRegistrosComAutoresEConsultas_QuandoProfissionalComVinculoLeProntuario()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var profissionalA = await CriarProfissionalPublicadoComGradeAsync(client, "Dra. Ana Souza");
        var profissionalB = await CriarProfissionalPublicadoComGradeAsync(client, "Dr. Breno Lima");
        var paciente = await CadastrarPacienteAsync(client);
        var inicio = Local(ProximaSegunda(), 8, 0);
        var consultaA = await CriarConsultaRealizadaEmAsync(client, paciente, profissionalA, inicio);
        var consultaB = await CriarConsultaRealizadaEmAsync(client, paciente, profissionalB, inicio);
        Autenticar(client, profissionalA.AccessToken);
        Assert.Equal(HttpStatusCode.Created,
            (await client.PostAsync(RegistroPath(consultaA), CorpoConteudo("Registro da Dra. Ana."))).StatusCode);
        Autenticar(client, profissionalB.AccessToken);
        Assert.Equal(HttpStatusCode.Created,
            (await client.PostAsync(RegistroPath(consultaB), CorpoConteudo("Registro do Dr. Breno."))).StatusCode);

        Autenticar(client, profissionalA.AccessToken);
        var resposta = await client.GetAsync(ProntuarioPath(paciente.UsuarioId));

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        using var payload = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        Assert.Equal("Paciente Teste", payload.RootElement.GetProperty("pacienteNome").GetString());
        var itens = payload.RootElement.GetProperty("itens");
        Assert.Equal(2, itens.GetArrayLength());

        var porAutor = itens.EnumerateArray().ToDictionary(
            item => item.GetProperty("autorId").GetGuid());
        var itemA = porAutor[profissionalA.UsuarioId];
        Assert.Equal("Dra. Ana Souza", itemA.GetProperty("autorNome").GetString());
        Assert.Equal("Registro da Dra. Ana.", itemA.GetProperty("conteudo").GetString());
        Assert.Equal(consultaA, itemA.GetProperty("consultaId").GetGuid());
        Assert.Equal(inicio, itemA.GetProperty("consultaInicio").GetDateTimeOffset());

        var itemB = porAutor[profissionalB.UsuarioId];
        Assert.Equal("Dr. Breno Lima", itemB.GetProperty("autorNome").GetString());
        Assert.Equal("Registro do Dr. Breno.", itemB.GetProperty("conteudo").GetString());
        Assert.Equal(consultaB, itemB.GetProperty("consultaId").GetGuid());

        var criadosEm = itens.EnumerateArray()
            .Select(item => item.GetProperty("criadoEm").GetDateTimeOffset())
            .ToList();
        Assert.True(criadosEm[0] <= criadosEm[1], "o prontuário é cronológico crescente");
    }

    [Fact]
    public async Task Deve_PaginarProntuarioEmOrdemCronologica_QuandoLeitorPedePaginaMenor()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var profissional = await CriarProfissionalPublicadoComGradeAsync(client, "Dra. Ana Souza");
        var paciente = await CadastrarPacienteAsync(client);
        var segunda = ProximaSegunda();
        var consulta1 = await CriarConsultaRealizadaEmAsync(client, paciente, profissional, Local(segunda, 8, 0));
        var consulta2 = await CriarConsultaRealizadaEmAsync(client, paciente, profissional, Local(segunda, 9, 0));
        Autenticar(client, profissional.AccessToken);
        Assert.Equal(HttpStatusCode.Created,
            (await client.PostAsync(RegistroPath(consulta1), CorpoConteudo("Primeiro registro."))).StatusCode);
        Assert.Equal(HttpStatusCode.Created,
            (await client.PostAsync(RegistroPath(consulta2), CorpoConteudo("Segundo registro."))).StatusCode);

        var pagina1 = await client.GetAsync($"{ProntuarioPath(paciente.UsuarioId)}?pagina=1&tamanhoPagina=1");
        Assert.Equal(HttpStatusCode.OK, pagina1.StatusCode);
        using var payload1 = JsonDocument.Parse(await pagina1.Content.ReadAsStringAsync());
        Assert.Equal(2, payload1.RootElement.GetProperty("totalRegistros").GetInt32());
        Assert.True(payload1.RootElement.GetProperty("temProximaPagina").GetBoolean());
        Assert.Equal("Primeiro registro.",
            payload1.RootElement.GetProperty("itens")[0].GetProperty("conteudo").GetString());

        var pagina2 = await client.GetAsync($"{ProntuarioPath(paciente.UsuarioId)}?pagina=2&tamanhoPagina=1");
        Assert.Equal(HttpStatusCode.OK, pagina2.StatusCode);
        using var payload2 = JsonDocument.Parse(await pagina2.Content.ReadAsStringAsync());
        Assert.Equal("Segundo registro.",
            payload2.RootElement.GetProperty("itens")[0].GetProperty("conteudo").GetString());
        Assert.False(payload2.RootElement.GetProperty("temProximaPagina").GetBoolean());
    }

    [Fact]
    public async Task Deve_RetornarNaoEncontrado_QuandoProfissionalSemVinculoLeProntuario()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var profissional = await CriarProfissionalPublicadoComGradeAsync(client, "Dra. Ana Souza");
        var paciente = await CadastrarPacienteAsync(client);
        var consultaId = await CriarConsultaRealizadaEmAsync(
            client, paciente, profissional, Local(ProximaSegunda(), 8, 0));
        Autenticar(client, profissional.AccessToken);
        Assert.Equal(HttpStatusCode.Created,
            (await client.PostAsync(RegistroPath(consultaId), CorpoConteudo("Texto qualquer."))).StatusCode);
        var semVinculo = await CriarProfissionalPublicadoComGradeAsync(client, "Dr. Breno Lima");

        Autenticar(client, semVinculo.AccessToken);
        var resposta = await client.GetAsync(ProntuarioPath(paciente.UsuarioId));

        await VerificarErroAsync(resposta, HttpStatusCode.NotFound, "prontuario-nao-encontrado");
    }

    [Fact]
    public async Task Deve_RetornarNaoEncontrado_QuandoPacienteNaoExiste()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var profissional = await CriarProfissionalPublicadoComGradeAsync(client, "Dra. Ana Souza");

        Autenticar(client, profissional.AccessToken);
        var resposta = await client.GetAsync(ProntuarioPath(Guid.CreateVersion7()));

        await VerificarErroAsync(resposta, HttpStatusCode.NotFound, "prontuario-nao-encontrado");
    }

    [Fact]
    public async Task Deve_RejeitarPaginacaoInvalida_QuandoPaginaForaDaFaixa()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var profissional = await CriarProfissionalPublicadoComGradeAsync(client, "Dra. Ana Souza");
        var paciente = await CadastrarPacienteAsync(client);
        await CriarConsultaRealizadaEmAsync(
            client, paciente, profissional, Local(ProximaSegunda(), 8, 0));

        Autenticar(client, profissional.AccessToken);
        var resposta = await client.GetAsync($"{ProntuarioPath(paciente.UsuarioId)}?pagina=0&tamanhoPagina=10");

        await VerificarErroAsync(resposta, HttpStatusCode.BadRequest, "paginacao-invalida");
    }

    [Fact]
    public async Task Deve_ListarApenasRealizadasSemRegistroDoProprioProfissional()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var profissionalA = await CriarProfissionalPublicadoComGradeAsync(client, "Dra. Ana Souza");
        var profissionalB = await CriarProfissionalPublicadoComGradeAsync(client, "Dr. Breno Lima");
        var paciente = await CadastrarPacienteAsync(client);
        var segunda = ProximaSegunda();
        var comRegistro = await CriarConsultaRealizadaEmAsync(client, paciente, profissionalA, Local(segunda, 8, 0));
        var semRegistroA = await CriarConsultaRealizadaEmAsync(client, paciente, profissionalA, Local(segunda, 9, 0));
        var semRegistroB = await CriarConsultaRealizadaEmAsync(client, paciente, profissionalB, Local(segunda, 8, 0));
        var agendadaA = await AgendarComoAsync(
            client, paciente, profissionalA.UsuarioId, Local(segunda.AddDays(7), 8, 0));
        Autenticar(client, profissionalA.AccessToken);
        Assert.Equal(HttpStatusCode.Created,
            (await client.PostAsync(RegistroPath(comRegistro), CorpoConteudo("Já registrado."))).StatusCode);

        var resposta = await client.GetAsync(ConsultasRealizadasPath(paciente.UsuarioId));

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        using var payload = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        var itens = payload.RootElement.GetProperty("itens");
        Assert.Equal(1, itens.GetArrayLength());
        Assert.Equal(semRegistroA, itens[0].GetProperty("id").GetGuid());
        Assert.Equal(Local(segunda, 9, 0), itens[0].GetProperty("inicio").GetDateTimeOffset());
        Assert.NotEqual(semRegistroB, itens[0].GetProperty("id").GetGuid());
        Assert.NotEqual(agendadaA, itens[0].GetProperty("id").GetGuid());
    }

    [Fact]
    public async Task Deve_RetornarNaoEncontrado_QuandoSemVinculoBuscaRealizadasSemRegistro()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var profissional = await CriarProfissionalPublicadoComGradeAsync(client, "Dra. Ana Souza");
        var paciente = await CadastrarPacienteAsync(client);
        await CriarConsultaRealizadaEmAsync(
            client, paciente, profissional, Local(ProximaSegunda(), 8, 0));
        var semVinculo = await CriarProfissionalPublicadoComGradeAsync(client, "Dr. Breno Lima");

        Autenticar(client, semVinculo.AccessToken);
        var resposta = await client.GetAsync(ConsultasRealizadasPath(paciente.UsuarioId));

        await VerificarErroAsync(resposta, HttpStatusCode.NotFound, "prontuario-nao-encontrado");
    }

    [Fact]
    public async Task Deve_RetornarNaoAutorizado_QuandoVisitanteLeProntuario()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();

        var resposta = await client.GetAsync(ProntuarioPath(Guid.CreateVersion7()));

        Assert.Equal(HttpStatusCode.Unauthorized, resposta.StatusCode);
    }

    [Fact]
    public async Task Deve_RetornarProibido_QuandoPacienteLeProntuarioDeProfissional()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var profissional = await CriarProfissionalPublicadoComGradeAsync(client, "Dra. Ana Souza");
        var paciente = await CadastrarPacienteAsync(client);
        await CriarConsultaRealizadaEmAsync(
            client, paciente, profissional, Local(ProximaSegunda(), 8, 0));

        Autenticar(client, paciente.AccessToken);
        var resposta = await client.GetAsync(ProntuarioPath(paciente.UsuarioId));

        Assert.Equal(HttpStatusCode.Forbidden, resposta.StatusCode);
    }

    [Fact]
    public async Task Deve_RetornarProibido_QuandoPacienteBuscaRealizadasSemRegistro()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var profissional = await CriarProfissionalPublicadoComGradeAsync(client, "Dra. Ana Souza");
        var paciente = await CadastrarPacienteAsync(client);
        await CriarConsultaRealizadaEmAsync(
            client, paciente, profissional, Local(ProximaSegunda(), 8, 0));

        Autenticar(client, paciente.AccessToken);
        var resposta = await client.GetAsync(ConsultasRealizadasPath(paciente.UsuarioId));

        Assert.Equal(HttpStatusCode.Forbidden, resposta.StatusCode);
    }

    [Fact]
    public async Task Deve_ManterAcessoAoProntuario_QuandoConsultaDoVinculoForCancelada()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var profissional = await CriarProfissionalPublicadoComGradeAsync(client, "Dra. Ana Souza");
        var paciente = await CadastrarPacienteAsync(client);
        var consultaId = await AgendarComoAsync(client, paciente, profissional.UsuarioId, Local(ProximaSegunda(), 8, 0));
        Assert.Equal(HttpStatusCode.OK,
            (await client.PostAsync($"/api/pacientes/minhas-consultas/{consultaId}/cancelar", null)).StatusCode);

        Autenticar(client, profissional.AccessToken);
        var prontuario = await client.GetAsync(ProntuarioPath(paciente.UsuarioId));
        var pacientes = await client.GetAsync(MeusPacientesPath);

        Assert.Equal(HttpStatusCode.OK, prontuario.StatusCode);
        Assert.Equal(HttpStatusCode.OK, pacientes.StatusCode);
        using var payload = JsonDocument.Parse(await pacientes.Content.ReadAsStringAsync());
        var item = Assert.Single(payload.RootElement.GetProperty("itens").EnumerateArray());
        Assert.Equal(paciente.UsuarioId, item.GetProperty("pacienteId").GetGuid());
    }

    [Fact]
    public async Task Deve_ListarApenasPacientesComVinculo_QuandoProfissionalAbreMeusPacientes()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var profissionalA = await CriarProfissionalPublicadoComGradeAsync(client, "Dra. Ana Souza");
        var profissionalB = await CriarProfissionalPublicadoComGradeAsync(client, "Dr. Breno Lima");
        var pacienteAntigo = await CadastrarPacienteAsync(client, "Júlia Antunes");
        var pacienteRecente = await CadastrarPacienteAsync(client, "Marcos Prado");
        var pacienteDeOutro = await CadastrarPacienteAsync(client, "Otávio Reis");
        var segunda = ProximaSegunda();
        var consultaAntiga = await CriarConsultaRealizadaEmAsync(
            client, pacienteAntigo, profissionalA, Local(segunda, 8, 0));
        await AgendarComoAsync(client, pacienteRecente, profissionalA.UsuarioId, Local(segunda, 9, 0));
        await AgendarComoAsync(client, pacienteDeOutro, profissionalB.UsuarioId, Local(segunda, 8, 0));
        Autenticar(client, profissionalA.AccessToken);
        Assert.Equal(HttpStatusCode.Created,
            (await client.PostAsync(RegistroPath(consultaAntiga), CorpoConteudo("Registro."))).StatusCode);

        var resposta = await client.GetAsync(MeusPacientesPath);

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        using var payload = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        Assert.Equal(2, payload.RootElement.GetProperty("totalRegistros").GetInt32());
        var itens = payload.RootElement.GetProperty("itens").EnumerateArray().ToList();
        Assert.Equal(pacienteRecente.UsuarioId, itens[0].GetProperty("pacienteId").GetGuid());
        Assert.Equal("Marcos Prado", itens[0].GetProperty("pacienteNome").GetString());
        Assert.Equal(Local(segunda, 9, 0), itens[0].GetProperty("consultaMaisRecenteInicio").GetDateTimeOffset());
        Assert.Equal(0, itens[0].GetProperty("totalRegistros").GetInt32());
        Assert.Equal(pacienteAntigo.UsuarioId, itens[1].GetProperty("pacienteId").GetGuid());
        Assert.Equal(1, itens[1].GetProperty("totalRegistros").GetInt32());
    }

    [Fact]
    public async Task Deve_FiltrarPorNomeSemAcentoNemCaixa_QuandoProfissionalBuscaMeusPacientes()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var profissional = await CriarProfissionalPublicadoComGradeAsync(client, "Dra. Ana Souza");
        var julia = await CadastrarPacienteAsync(client, "Júlia Antunes");
        var marcos = await CadastrarPacienteAsync(client, "Marcos Prado");
        var segunda = ProximaSegunda();
        await AgendarComoAsync(client, julia, profissional.UsuarioId, Local(segunda, 8, 0));
        await AgendarComoAsync(client, marcos, profissional.UsuarioId, Local(segunda, 9, 0));

        Autenticar(client, profissional.AccessToken);
        var resposta = await client.GetAsync($"{MeusPacientesPath}?nome=JULIA");

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        using var payload = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        var item = Assert.Single(payload.RootElement.GetProperty("itens").EnumerateArray());
        Assert.Equal(julia.UsuarioId, item.GetProperty("pacienteId").GetGuid());
    }

    [Fact]
    public async Task Deve_PaginarMeusPacientes_QuandoProfissionalPedePaginaMenor()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var profissional = await CriarProfissionalPublicadoComGradeAsync(client, "Dra. Ana Souza");
        var primeiro = await CadastrarPacienteAsync(client, "Júlia Antunes");
        var segundo = await CadastrarPacienteAsync(client, "Marcos Prado");
        var segunda = ProximaSegunda();
        await AgendarComoAsync(client, primeiro, profissional.UsuarioId, Local(segunda, 8, 0));
        await AgendarComoAsync(client, segundo, profissional.UsuarioId, Local(segunda, 9, 0));

        Autenticar(client, profissional.AccessToken);
        var resposta = await client.GetAsync($"{MeusPacientesPath}?pagina=2&tamanhoPagina=1");

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        using var payload = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        Assert.Equal(2, payload.RootElement.GetProperty("totalPaginas").GetInt32());
        Assert.False(payload.RootElement.GetProperty("temProximaPagina").GetBoolean());
        var item = Assert.Single(payload.RootElement.GetProperty("itens").EnumerateArray());
        Assert.Equal(primeiro.UsuarioId, item.GetProperty("pacienteId").GetGuid());
    }

    [Theory]
    [InlineData("pagina=0")]
    [InlineData("tamanhoPagina=101")]
    public async Task Deve_RejeitarPaginacaoInvalida_QuandoProfissionalListaMeusPacientes(string consulta)
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var profissional = await CriarProfissionalAsync(client, "Dra. Ana Souza");

        Autenticar(client, profissional.AccessToken);
        var resposta = await client.GetAsync($"{MeusPacientesPath}?{consulta}");

        await VerificarErroAsync(resposta, HttpStatusCode.BadRequest, "paginacao-invalida");
    }

    [Fact]
    public async Task Deve_RejeitarFiltroDeNome_QuandoTextoPassaDoTeto()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var profissional = await CriarProfissionalAsync(client, "Dra. Ana Souza");

        Autenticar(client, profissional.AccessToken);
        var resposta = await client.GetAsync($"{MeusPacientesPath}?nome={new string('a', 101)}");

        await VerificarErroAsync(resposta, HttpStatusCode.BadRequest, "filtro-nome-invalido");
    }

    [Fact]
    public async Task Deve_RetornarNaoAutorizado_QuandoVisitanteListaMeusPacientes()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();

        var resposta = await client.GetAsync(MeusPacientesPath);

        Assert.Equal(HttpStatusCode.Unauthorized, resposta.StatusCode);
    }

    [Fact]
    public async Task Deve_RetornarProibido_QuandoPacienteListaMeusPacientes()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var paciente = await CadastrarPacienteAsync(client);

        Autenticar(client, paciente.AccessToken);
        var resposta = await client.GetAsync(MeusPacientesPath);

        Assert.Equal(HttpStatusCode.Forbidden, resposta.StatusCode);
    }

    // ── helpers (o arranjo vive em CenarioClinico) ─────────────────────────────────

    private const string MeusPacientesPath = "/api/profissionais/meus-pacientes";

    private static string RegistroPath(Guid consultaId) => CenarioClinico.RegistroPath(consultaId);

    private static string ProntuarioPath(Guid pacienteId) => CenarioClinico.ProntuarioPath(pacienteId);

    private static string ConsultasRealizadasPath(Guid pacienteId) =>
        $"{ProntuarioPath(pacienteId)}/consultas-realizadas";

    private static StringContent CorpoConteudo(string conteudo) => CenarioClinico.Json(new { conteudo });

    private static DateOnly ProximaSegunda() => CenarioClinico.ProximaSegunda();

    private static DateTimeOffset Local(DateOnly data, int hora, int minuto) =>
        CenarioClinico.Local(data, hora, minuto);

    private static void Autenticar(HttpClient client, string accessToken) =>
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);

    private static Task VerificarErroAsync(HttpResponseMessage resposta, HttpStatusCode esperado, string tipo) =>
        CenarioClinico.VerificarErroAsync(resposta, esperado, tipo);

    private CenarioClinico Cenario(HttpClient client) => new(client, _postgres.ConnectionString);

    private Task<Guid> CriarConsultaRealizadaEmAsync(
        HttpClient client, SessaoClinica paciente, SessaoClinica profissional, DateTimeOffset inicio) =>
        Cenario(client).CriarConsultaRealizadaAsync(paciente, profissional, inicio);

    private Task<Guid> AgendarComoAsync(
        HttpClient client, SessaoClinica paciente, Guid professionalId, DateTimeOffset inicio) =>
        Cenario(client).AgendarAsync(paciente, professionalId, inicio);

    private Task<SessaoClinica> CriarProfissionalAsync(HttpClient client, string nome) =>
        Cenario(client).CriarProfissionalAsync(nome);

    private Task<SessaoClinica> CriarProfissionalPublicadoComGradeAsync(HttpClient client, string nome) =>
        Cenario(client).CriarProfissionalPublicadoComGradeAsync(nome);

    private Task<SessaoClinica> CadastrarPacienteAsync(HttpClient client, string nome = "Paciente Teste") =>
        Cenario(client).CadastrarPacienteAsync(nome);
}
