using System.Net;
using System.Text.Json;

namespace Vivora.IntegrationTests;

/// <summary>
/// HU-015 AC1/AC3 — histórico de consultas do paciente: todas as consultas do titular —
/// agendadas, realizadas e canceladas —, da mais recente à mais antiga, com data, horário e
/// profissional, filtráveis por situação e paginadas na origem (Premissa V). O titular vem do
/// sub do JWT: outro paciente só vê as próprias, profissional (mesmo com vínculo) recebe 403
/// e visitante 401.
/// </summary>
[Collection("vivora-api")]
public sealed class MeuHistoricoIntegrationTests
{
    private const string MeuHistoricoPath = "/api/pacientes/meu-historico";
    private const string MinhasConsultasPath = "/api/pacientes/minhas-consultas";

    private readonly VivoraPostgresFixture _postgres;

    public MeuHistoricoIntegrationTests(VivoraPostgresFixture postgres) => _postgres = postgres;

    [Fact]
    public async Task Deve_ListarHistoricoDoMaisRecenteAoMaisAntigo_QuandoPacienteTemConsultasEmTodasAsSituacoes()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var cenario = new CenarioClinico(client, _postgres.ConnectionString);
        var (profissional, paciente, realizada, agendada, cancelada) = await MontarHistoricoAsync(cenario, client);

        cenario.Autenticar(paciente);
        var resposta = await client.GetAsync(MeuHistoricoPath);

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        using var payload = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        var raiz = payload.RootElement;
        Assert.Equal(3, raiz.GetProperty("totalRegistros").GetInt32());
        var itens = raiz.GetProperty("itens").EnumerateArray().ToList();
        Assert.Equal([cancelada, agendada, realizada], itens.Select(item => item.GetProperty("id").GetGuid()));
        Assert.Equal(["cancelled", "scheduled", "completed"], itens.Select(item => item.GetProperty("status").GetString()));
        var segunda = CenarioClinico.ProximaSegunda();
        Assert.Equal(CenarioClinico.Local(segunda, 9, 0), itens[0].GetProperty("inicio").GetDateTimeOffset());
        Assert.Equal(CenarioClinico.Local(segunda, 9, 30), itens[0].GetProperty("fim").GetDateTimeOffset());
        Assert.All(itens, item =>
        {
            Assert.Equal(profissional.UsuarioId, item.GetProperty("profissionalId").GetGuid());
            Assert.Equal("Dra. Ana Souza", item.GetProperty("profissionalNome").GetString());
        });
    }

    [Fact]
    public async Task Deve_FiltrarHistoricoPorSituacao_QuandoSituacaoInformada()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var cenario = new CenarioClinico(client, _postgres.ConnectionString);
        var (_, paciente, realizada, _, _) = await MontarHistoricoAsync(cenario, client);

        cenario.Autenticar(paciente);
        var resposta = await client.GetAsync($"{MeuHistoricoPath}?situacao=completed");

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        using var payload = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        var item = Assert.Single(payload.RootElement.GetProperty("itens").EnumerateArray());
        Assert.Equal(realizada, item.GetProperty("id").GetGuid());
        Assert.Equal(1, payload.RootElement.GetProperty("totalRegistros").GetInt32());
    }

    [Fact]
    public async Task Deve_RecusarFiltro_QuandoSituacaoDesconhecida()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var cenario = new CenarioClinico(client, _postgres.ConnectionString);
        cenario.Autenticar(await cenario.CadastrarPacienteAsync());

        var resposta = await client.GetAsync($"{MeuHistoricoPath}?situacao=pending");

        await CenarioClinico.VerificarErroAsync(resposta, HttpStatusCode.BadRequest, "situacao-invalida");
    }

    [Fact]
    public async Task Deve_RecusarPaginacao_QuandoForaDosLimites()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var cenario = new CenarioClinico(client, _postgres.ConnectionString);
        cenario.Autenticar(await cenario.CadastrarPacienteAsync());

        var paginaZero = await client.GetAsync($"{MeuHistoricoPath}?pagina=0");
        var tamanhoMaior = await client.GetAsync($"{MeuHistoricoPath}?tamanhoPagina=101");

        await CenarioClinico.VerificarErroAsync(paginaZero, HttpStatusCode.BadRequest, "paginacao-invalida");
        await CenarioClinico.VerificarErroAsync(tamanhoMaior, HttpStatusCode.BadRequest, "paginacao-invalida");
    }

    [Fact]
    public async Task Deve_MostrarSomenteAsProprias_QuandoOutroPacienteAbreOHistorico()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var cenario = new CenarioClinico(client, _postgres.ConnectionString);
        await MontarHistoricoAsync(cenario, client);
        var outro = await cenario.CadastrarPacienteAsync("Outro Paciente");

        cenario.Autenticar(outro);
        var resposta = await client.GetAsync(MeuHistoricoPath);

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        using var payload = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        Assert.Empty(payload.RootElement.GetProperty("itens").EnumerateArray());
        Assert.Equal(0, payload.RootElement.GetProperty("totalRegistros").GetInt32());
    }

    [Fact]
    public async Task Deve_NegarHistorico_QuandoUsuarioEProfissionalComVinculo()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var cenario = new CenarioClinico(client, _postgres.ConnectionString);
        var (profissional, _, _) = await cenario.CriarVinculoAsync();

        cenario.Autenticar(profissional);
        var resposta = await client.GetAsync(MeuHistoricoPath);

        Assert.Equal(HttpStatusCode.Forbidden, resposta.StatusCode);
    }

    [Fact]
    public async Task Deve_ExigirAutenticacao_QuandoVisitanteAbreOHistorico()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();

        var resposta = await client.GetAsync(MeuHistoricoPath);

        Assert.Equal(HttpStatusCode.Unauthorized, resposta.StatusCode);
    }

    // Uma consulta de cada situação na mesma segunda: 08:00 realizada, 08:30 agendada e
    // 09:00 cancelada pelo próprio paciente.
    private static async Task<(SessaoClinica Profissional, SessaoClinica Paciente, Guid Realizada, Guid Agendada, Guid Cancelada)>
        MontarHistoricoAsync(CenarioClinico cenario, HttpClient client)
    {
        var (profissional, paciente, realizada) = await cenario.CriarVinculoAsync();
        var segunda = CenarioClinico.ProximaSegunda();
        var agendada = await cenario.AgendarAsync(paciente, profissional.UsuarioId, CenarioClinico.Local(segunda, 8, 30));
        var cancelada = await cenario.AgendarAsync(paciente, profissional.UsuarioId, CenarioClinico.Local(segunda, 9, 0));
        Assert.Equal(HttpStatusCode.OK,
            (await client.PostAsync($"{MinhasConsultasPath}/{cancelada}/cancelar", null)).StatusCode);
        return (profissional, paciente, realizada, agendada, cancelada);
    }
}
