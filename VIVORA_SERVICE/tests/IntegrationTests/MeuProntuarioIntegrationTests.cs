using System.Net;
using System.Text.Json;

namespace Vivora.IntegrationTests;

/// <summary>
/// HU-015 AC2/AC3/AC4 — prontuário do próprio paciente: tudo o que foi registrado sobre o
/// titular — registros de atendimento e pedidos de exames de todos os autores —, do mais
/// recente ao mais antigo, com autor e data, paginado na origem (Premissa V). Com a consulta
/// informada, só os registros daquele atendimento e os pedidos vinculados a ele. O titular vem
/// do sub do JWT: consulta de outro paciente devolve 404 sem confirmar existência, outro
/// paciente só vê o próprio, profissional (mesmo com vínculo) recebe 403 e visitante 401.
/// </summary>
[Collection("vivora-api")]
public sealed class MeuProntuarioIntegrationTests
{
    private const string MeuProntuarioPath = "/api/pacientes/meu-prontuario";

    private readonly VivoraPostgresFixture _postgres;

    public MeuProntuarioIntegrationTests(VivoraPostgresFixture postgres) => _postgres = postgres;

    private static string PedidosPath(Guid pacienteId) => $"{CenarioClinico.ProntuarioPath(pacienteId)}/pedidos-exames";

    [Fact]
    public async Task Deve_MostrarTudoQueFoiRegistradoDoMaisRecenteAoMaisAntigo_QuandoPacienteAbreOProntuario()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var cenario = new CenarioClinico(client, _postgres.ConnectionString);
        var (profissionalA, paciente, consultaA) = await cenario.CriarVinculoAsync("Dra. Ana Souza");
        var profissionalB = await cenario.CriarProfissionalPublicadoComGradeAsync("Dr. Breno Lima");
        await cenario.CriarConsultaRealizadaAsync(paciente, profissionalB, CenarioClinico.Local(CenarioClinico.ProximaSegunda(), 9, 0));
        await RegistrarAsync(cenario, client, profissionalA, consultaA, "Pressão controlada.");
        await PedirAsync(cenario, client, profissionalB, paciente.UsuarioId, new { exames = "Hemograma completo." });

        cenario.Autenticar(paciente);
        var resposta = await client.GetAsync(MeuProntuarioPath);

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        using var payload = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        var raiz = payload.RootElement;
        Assert.Equal(paciente.UsuarioId, raiz.GetProperty("pacienteId").GetGuid());
        Assert.Equal(2, raiz.GetProperty("totalRegistros").GetInt32());
        var itens = raiz.GetProperty("itens").EnumerateArray().ToList();
        Assert.Equal(["pedido-exames", "registro"], itens.Select(item => item.GetProperty("tipo").GetString()));
        Assert.Equal("Dr. Breno Lima", itens[0].GetProperty("autorNome").GetString());
        Assert.Equal("Hemograma completo.", itens[0].GetProperty("exames").GetString());
        Assert.Equal("Dra. Ana Souza", itens[1].GetProperty("autorNome").GetString());
        Assert.Equal("Pressão controlada.", itens[1].GetProperty("conteudo").GetString());
        Assert.Equal(consultaA, itens[1].GetProperty("consultaId").GetGuid());
        Assert.True(
            itens[0].GetProperty("criadoEm").GetDateTimeOffset() >= itens[1].GetProperty("criadoEm").GetDateTimeOffset(),
            "o mais recente vem primeiro");
    }

    [Fact]
    public async Task Deve_MostrarRegistroEPedidosDoAtendimento_QuandoConsultaInformada()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var cenario = new CenarioClinico(client, _postgres.ConnectionString);
        var (profissional, paciente, consulta) = await cenario.CriarVinculoAsync();
        var outraConsulta = await cenario.CriarConsultaRealizadaAsync(
            paciente, profissional, CenarioClinico.Local(CenarioClinico.ProximaSegunda(), 9, 0));
        await RegistrarAsync(cenario, client, profissional, consulta, "Registro do atendimento.");
        await RegistrarAsync(cenario, client, profissional, outraConsulta, "Registro de outro atendimento.");
        await PedirAsync(cenario, client, profissional, paciente.UsuarioId, new { exames = "Glicemia.", consultaId = consulta });
        await PedirAsync(cenario, client, profissional, paciente.UsuarioId, new { exames = "Pedido avulso." });

        cenario.Autenticar(paciente);
        var resposta = await client.GetAsync($"{MeuProntuarioPath}?consultaId={consulta}");

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        using var payload = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        var itens = payload.RootElement.GetProperty("itens").EnumerateArray().ToList();
        Assert.Equal(2, itens.Count);
        Assert.All(itens, item => Assert.Equal(consulta, item.GetProperty("consultaId").GetGuid()));
        Assert.Equal(["pedido-exames", "registro"], itens.Select(item => item.GetProperty("tipo").GetString()));
        Assert.Equal("Glicemia.", itens[0].GetProperty("exames").GetString());
        Assert.Equal("Registro do atendimento.", itens[1].GetProperty("conteudo").GetString());
    }

    [Fact]
    public async Task Deve_NegarAtendimento_QuandoConsultaEDeOutroPaciente()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var cenario = new CenarioClinico(client, _postgres.ConnectionString);
        var (profissional, _, consultaAlheia) = await cenario.CriarVinculoAsync();
        await RegistrarAsync(cenario, client, profissional, consultaAlheia, "Conteúdo sigiloso.");
        var intruso = await cenario.CadastrarPacienteAsync("Outro Paciente");

        cenario.Autenticar(intruso);
        var alheia = await client.GetAsync($"{MeuProntuarioPath}?consultaId={consultaAlheia}");
        var inexistente = await client.GetAsync($"{MeuProntuarioPath}?consultaId={Guid.NewGuid()}");

        await CenarioClinico.VerificarErroAsync(alheia, HttpStatusCode.NotFound, "consulta-nao-encontrada");
        await CenarioClinico.VerificarErroAsync(inexistente, HttpStatusCode.NotFound, "consulta-nao-encontrada");
        Assert.Equal(await alheia.Content.ReadAsStringAsync(), await inexistente.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Deve_MostrarSomenteOProprio_QuandoOutroPacienteAbreOProntuario()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var cenario = new CenarioClinico(client, _postgres.ConnectionString);
        var (profissional, _, consulta) = await cenario.CriarVinculoAsync();
        await RegistrarAsync(cenario, client, profissional, consulta, "Conteúdo sigiloso.");
        var outro = await cenario.CadastrarPacienteAsync("Outro Paciente");

        cenario.Autenticar(outro);
        var resposta = await client.GetAsync(MeuProntuarioPath);

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        var corpo = await resposta.Content.ReadAsStringAsync();
        Assert.DoesNotContain("Conteúdo sigiloso.", corpo, StringComparison.Ordinal);
        using var payload = JsonDocument.Parse(corpo);
        Assert.Equal(0, payload.RootElement.GetProperty("totalRegistros").GetInt32());
    }

    [Fact]
    public async Task Deve_RecusarPaginacao_QuandoForaDosLimites()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var cenario = new CenarioClinico(client, _postgres.ConnectionString);
        cenario.Autenticar(await cenario.CadastrarPacienteAsync());

        var paginaZero = await client.GetAsync($"{MeuProntuarioPath}?pagina=0");
        var tamanhoMaior = await client.GetAsync($"{MeuProntuarioPath}?tamanhoPagina=101");

        await CenarioClinico.VerificarErroAsync(paginaZero, HttpStatusCode.BadRequest, "paginacao-invalida");
        await CenarioClinico.VerificarErroAsync(tamanhoMaior, HttpStatusCode.BadRequest, "paginacao-invalida");
    }

    [Fact]
    public async Task Deve_NegarProntuario_QuandoUsuarioEProfissionalComVinculo()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var cenario = new CenarioClinico(client, _postgres.ConnectionString);
        var (profissional, _, _) = await cenario.CriarVinculoAsync();

        cenario.Autenticar(profissional);
        var resposta = await client.GetAsync(MeuProntuarioPath);

        Assert.Equal(HttpStatusCode.Forbidden, resposta.StatusCode);
    }

    [Fact]
    public async Task Deve_ExigirAutenticacao_QuandoVisitanteAbreOProntuario()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();

        var resposta = await client.GetAsync(MeuProntuarioPath);

        Assert.Equal(HttpStatusCode.Unauthorized, resposta.StatusCode);
    }

    private static async Task RegistrarAsync(
        CenarioClinico cenario, HttpClient client, SessaoClinica profissional, Guid consultaId, string conteudo)
    {
        cenario.Autenticar(profissional);
        Assert.Equal(HttpStatusCode.Created,
            (await client.PostAsync(CenarioClinico.RegistroPath(consultaId), CenarioClinico.Json(new { conteudo }))).StatusCode);
    }

    private static async Task PedirAsync(
        CenarioClinico cenario, HttpClient client, SessaoClinica profissional, Guid pacienteId, object corpo)
    {
        cenario.Autenticar(profissional);
        Assert.Equal(HttpStatusCode.Created,
            (await client.PostAsync(PedidosPath(pacienteId), CenarioClinico.Json(corpo))).StatusCode);
    }
}
