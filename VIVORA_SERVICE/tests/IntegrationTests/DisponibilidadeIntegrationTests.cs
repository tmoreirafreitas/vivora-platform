using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Npgsql;

namespace Vivora.IntegrationTests;

/// <summary>
/// HU-007 — disponibilidade de atendimento: o profissional publica a grade semanal e a
/// duração (AC1), bloqueia dias ou horários pontuais sem afetar o resto (AC2/AC4), edita a
/// grade valendo para os horários futuros (AC5) e o paciente encontra os horários livres
/// calculados na leitura apenas para profissionais publicados (AC1). O bloqueio sobre
/// consulta marcada (AC3) e a detecção de sobreposição com o contrato de Scheduling têm
/// suíte própria (DisponibilidadeConflitoIntegrationTests).
/// </summary>
[Collection("vivora-api")]
public sealed class DisponibilidadeIntegrationTests
{
    private const string CadastroProfissionalPath = "/api/profissionais";
    private const string CadastroPacientePath = "/api/identidade/pacientes";
    private const string MinhaDisponibilidadePath = "/api/profissionais/minha-disponibilidade";
    private const string MinhasExcecoesPath = "/api/profissionais/minhas-excecoes";

    private readonly VivoraPostgresFixture _postgres;

    public DisponibilidadeIntegrationTests(VivoraPostgresFixture postgres) => _postgres = postgres;

    // ── minha disponibilidade (dono) ─────────────────────────────────────────────

    [Fact]
    public async Task Deve_RetornarDisponibilidadePadrao_QuandoProfissionalNuncaConfigurou()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var sessao = await CriarProfissionalAsync(client);
        Autenticar(client, sessao.AccessToken);

        var resposta = await client.GetAsync(MinhaDisponibilidadePath);

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        using var payload = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        var raiz = payload.RootElement;
        Assert.Equal(30, raiz.GetProperty("duracaoMinutos").GetInt32());
        Assert.Equal("America/Sao_Paulo", raiz.GetProperty("fuso").GetString());
        Assert.Empty(raiz.GetProperty("faixas").EnumerateArray());
        // Exceções não moram mais no agregado: têm listagem paginada própria.
        Assert.False(raiz.TryGetProperty("excecoes", out _));
    }

    [Fact]
    public async Task Deve_PublicarGradeComDuracao_QuandoProfissionalPendenteSalvar()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var sessao = await CriarProfissionalAsync(client);
        Autenticar(client, sessao.AccessToken);

        var resposta = await SalvarGradeAsync(client, duracao: 30,
            faixas: [(1, "08:00", "12:00"), (1, "14:00", "18:00"), (3, "09:00", "11:00")]);

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        var corpoPut = await resposta.Content.ReadAsStringAsync();
        using var payload = JsonDocument.Parse(corpoPut);
        var raiz = payload.RootElement;
        Assert.Equal(30, raiz.GetProperty("duracaoMinutos").GetInt32());
        var faixas = raiz.GetProperty("faixas").EnumerateArray().ToList();
        Assert.Equal(3, faixas.Count);
        Assert.Contains(faixas, f => f.GetProperty("diaSemana").GetInt32() == 1 &&
            f.GetProperty("inicio").GetString() == "14:00");
        Assert.All(faixas, f => Assert.True(Guid.TryParse(f.GetProperty("id").GetString(), out _)));

        // E a leitura relê exatamente o que foi salvo.
        var leitura = await client.GetAsync(MinhaDisponibilidadePath);
        Assert.Equal(corpoPut, await leitura.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Deve_SubstituirGradeInteira_QuandoSalvarDeNovo()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var sessao = await CriarProfissionalAsync(client);
        Autenticar(client, sessao.AccessToken);
        Assert.Equal(HttpStatusCode.OK, (await SalvarGradeAsync(client, 30, [(1, "08:00", "12:00")])).StatusCode);

        var resposta = await SalvarGradeAsync(client, duracao: 45, faixas: [(5, "10:00", "12:00")]);

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        using var payload = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        var raiz = payload.RootElement;
        Assert.Equal(45, raiz.GetProperty("duracaoMinutos").GetInt32());
        var faixa = Assert.Single(raiz.GetProperty("faixas").EnumerateArray());
        Assert.Equal(5, faixa.GetProperty("diaSemana").GetInt32());
    }

    [Fact]
    public async Task Deve_RejeitarGradeComFaixasSobrepostas_QuandoMesmoDiaSeCruzar()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var sessao = await CriarProfissionalAsync(client);
        Autenticar(client, sessao.AccessToken);

        var resposta = await SalvarGradeAsync(client, 30, [(2, "08:00", "11:00"), (2, "10:30", "12:00")]);

        await VerificarErroAsync(resposta, HttpStatusCode.UnprocessableEntity, "faixa-sobreposta");
    }

    [Fact]
    public async Task Deve_RejeitarDuracaoMaiorQueMenorFaixa_QuandoDuracaoNaoCouberNaGrade()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var sessao = await CriarProfissionalAsync(client);
        Autenticar(client, sessao.AccessToken);

        var resposta = await SalvarGradeAsync(client, 60, [(2, "08:00", "08:45")]);

        await VerificarErroAsync(resposta, HttpStatusCode.UnprocessableEntity, "duracao-maior-que-a-menor-faixa");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(481)]
    public async Task Deve_RejeitarDuracaoForaDaFaixa_QuandoSalvarGrade(int duracao)
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var sessao = await CriarProfissionalAsync(client);
        Autenticar(client, sessao.AccessToken);

        var resposta = await SalvarGradeAsync(client, duracao, [(2, "08:00", "12:00")]);

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
    }

    [Fact]
    public async Task Deve_RejeitarFaixaInvalida_QuandoFimNaoPosteriorOuDiaForaDeUmASete()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var sessao = await CriarProfissionalAsync(client);
        Autenticar(client, sessao.AccessToken);

        var fimInvalido = await SalvarGradeAsync(client, 30, [(2, "09:00", "09:00")]);
        var diaInvalido = await SalvarGradeAsync(client, 30, [(8, "08:00", "09:00")]);

        Assert.Equal(HttpStatusCode.BadRequest, fimInvalido.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, diaInvalido.StatusCode);
    }

    [Fact]
    public async Task Deve_RetornarNaoAutorizado_QuandoAnonimoAcessarMinhaDisponibilidade()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync(MinhaDisponibilidadePath)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await SalvarGradeAsync(client, 30, [(1, "08:00", "09:00")])).StatusCode);
    }

    [Fact]
    public async Task Deve_RetornarProibido_QuandoPacienteAcessarMinhaDisponibilidade()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        Autenticar(client, await CadastrarPacienteEObterTokenAsync(client));

        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(MinhaDisponibilidadePath)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await SalvarGradeAsync(client, 30, [(1, "08:00", "09:00")])).StatusCode);
    }

    // ── exceções (dono) ──────────────────────────────────────────────────────────

    [Fact]
    public async Task Deve_CriarBloqueioConvertendoFusoLocalParaUtc_QuandoProfissionalBloquearDia()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var sessao = await CriarProfissionalAsync(client);
        Autenticar(client, sessao.AccessToken);
        var segunda = ProximaSegunda();

        var resposta = await CriarExcecaoAsync(client, "day_off",
            $"{segunda:yyyy-MM-dd}T00:00:00", $"{segunda.AddDays(1):yyyy-MM-dd}T00:00:00", "Folga");

        Assert.Equal(HttpStatusCode.Created, resposta.StatusCode);
        using var payload = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        var raiz = payload.RootElement;
        Assert.Equal("day_off", raiz.GetProperty("tipo").GetString());
        Assert.Equal("Folga", raiz.GetProperty("motivo").GetString());
        Assert.Equal(
            new DateTimeOffset(segunda.ToDateTime(TimeOnly.MinValue), TimeSpan.FromHours(-3)),
            raiz.GetProperty("inicio").GetDateTimeOffset());
    }

    [Fact]
    public async Task Deve_MostrarExcecaoNaListagem_QuandoBloqueioForCriado()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var sessao = await CriarProfissionalAsync(client);
        Autenticar(client, sessao.AccessToken);
        var segunda = ProximaSegunda();
        var criada = await CriarExcecaoAsync(client, "block",
            $"{segunda:yyyy-MM-dd}T09:00:00", $"{segunda:yyyy-MM-dd}T10:00:00", null);
        Assert.Equal(HttpStatusCode.Created, criada.StatusCode);

        var leitura = await client.GetAsync($"{MinhasExcecoesPath}?pagina=1&tamanhoPagina=10");
        using var payload = JsonDocument.Parse(await leitura.Content.ReadAsStringAsync());
        var excecao = Assert.Single(payload.RootElement.GetProperty("itens").EnumerateArray());
        Assert.Equal("block", excecao.GetProperty("tipo").GetString());
        Assert.Equal(JsonValueKind.Null, excecao.GetProperty("motivo").ValueKind);
        Assert.Equal(1, payload.RootElement.GetProperty("totalRegistros").GetInt32());
    }

    [Fact]
    public async Task Deve_ListarExcecoesFuturasPaginadas_QuandoProfissionalTemDozeBloqueios()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var sessao = await CriarProfissionalAsync(client);
        Autenticar(client, sessao.AccessToken);
        var ids = new List<Guid>();
        for (var dia = 1; dia <= 12; dia++)
        {
            var inicio = DateTime.UtcNow.Date.AddDays(dia).AddHours(12);
            ids.Add(await InserirExcecaoSeedAsync(
                sessao.UsuarioId, inicio, inicio.AddHours(1)));
        }

        // Um bloqueio já encerrado nunca compõe a listagem do dono.
        var ontem = DateTime.UtcNow.Date.AddDays(-1).AddHours(12);
        await InserirExcecaoSeedAsync(sessao.UsuarioId, ontem, ontem.AddHours(1));

        var paginaUm = await client.GetAsync($"{MinhasExcecoesPath}?pagina=1&tamanhoPagina=10");
        Assert.Equal(HttpStatusCode.OK, paginaUm.StatusCode);
        using var payloadUm = JsonDocument.Parse(await paginaUm.Content.ReadAsStringAsync());
        var raizUm = payloadUm.RootElement;
        var itensUm = raizUm.GetProperty("itens").EnumerateArray().ToList();
        Assert.Equal(10, itensUm.Count);
        Assert.Equal(12, raizUm.GetProperty("totalRegistros").GetInt32());
        Assert.Equal(2, raizUm.GetProperty("totalPaginas").GetInt32());
        Assert.True(raizUm.GetProperty("temProximaPagina").GetBoolean());
        Assert.False(raizUm.GetProperty("temPaginaAnterior").GetBoolean());
        Assert.Equal(ids[0], itensUm[0].GetProperty("id").GetGuid());
        Assert.Equal(ids[9], itensUm[9].GetProperty("id").GetGuid());

        var paginaDois = await client.GetAsync($"{MinhasExcecoesPath}?pagina=2&tamanhoPagina=10");
        using var payloadDois = JsonDocument.Parse(await paginaDois.Content.ReadAsStringAsync());
        var itensDois = payloadDois.RootElement.GetProperty("itens").EnumerateArray().ToList();
        Assert.Equal(2, itensDois.Count);
        Assert.Equal(ids[10], itensDois[0].GetProperty("id").GetGuid());
        Assert.False(payloadDois.RootElement.GetProperty("temProximaPagina").GetBoolean());
        Assert.True(payloadDois.RootElement.GetProperty("temPaginaAnterior").GetBoolean());
    }

    [Fact]
    public async Task Deve_RetornarPaginaVaziaDeExcecoes_QuandoNenhumBloqueioFuturo()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var sessao = await CriarProfissionalAsync(client);
        Autenticar(client, sessao.AccessToken);

        var resposta = await client.GetAsync(MinhasExcecoesPath);

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        using var payload = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        Assert.Empty(payload.RootElement.GetProperty("itens").EnumerateArray());
        Assert.Equal(0, payload.RootElement.GetProperty("totalRegistros").GetInt32());
    }

    [Fact]
    public async Task Deve_RejeitarPaginacaoInvalidaDeExcecoes_QuandoPaginaForaDaPremissaV()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var sessao = await CriarProfissionalAsync(client);
        Autenticar(client, sessao.AccessToken);

        var paginaZero = await client.GetAsync($"{MinhasExcecoesPath}?pagina=0");
        var tamanhoMaior = await client.GetAsync($"{MinhasExcecoesPath}?tamanhoPagina=101");

        await VerificarErroAsync(paginaZero, HttpStatusCode.BadRequest, "paginacao-invalida");
        await VerificarErroAsync(tamanhoMaior, HttpStatusCode.BadRequest, "paginacao-invalida");
    }

    [Fact]
    public async Task Deve_RetornarNaoAutorizadoEProibido_QuandoAcessarListagemDeExcecoes()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();

        var anonimo = await client.GetAsync(MinhasExcecoesPath);
        Autenticar(client, await CadastrarPacienteEObterTokenAsync(client));
        var paciente = await client.GetAsync(MinhasExcecoesPath);

        Assert.Equal(HttpStatusCode.Unauthorized, anonimo.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, paciente.StatusCode);
    }

    [Fact]
    public async Task Deve_RejeitarExcecaoSobreposta_QuandoPeriodoJaEstiverBloqueado()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var sessao = await CriarProfissionalAsync(client);
        Autenticar(client, sessao.AccessToken);
        var segunda = ProximaSegunda();
        Assert.Equal(HttpStatusCode.Created, (await CriarExcecaoAsync(client, "day_off",
            $"{segunda:yyyy-MM-dd}T00:00:00", $"{segunda.AddDays(1):yyyy-MM-dd}T00:00:00", null)).StatusCode);

        var resposta = await CriarExcecaoAsync(client, "block",
            $"{segunda:yyyy-MM-dd}T09:00:00", $"{segunda:yyyy-MM-dd}T10:00:00", null);

        await VerificarErroAsync(resposta, HttpStatusCode.Conflict, "excecao-sobreposta");
    }

    [Fact]
    public async Task Deve_RejeitarExcecaoEncerrada_QuandoPeriodoJaPassou()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var sessao = await CriarProfissionalAsync(client);
        Autenticar(client, sessao.AccessToken);

        var resposta = await CriarExcecaoAsync(client, "block",
            "2020-01-06T08:00:00", "2020-01-06T09:00:00", null);

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
        using var payload = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        Assert.Equal("excecao-no-passado", payload.RootElement.GetProperty("type").GetString());
    }

    [Fact]
    public async Task Deve_RejeitarExcecaoInvalida_QuandoTipoDesconhecidoOuFimNaoPosterior()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var sessao = await CriarProfissionalAsync(client);
        Autenticar(client, sessao.AccessToken);
        var segunda = ProximaSegunda();

        var tipoInvalido = await CriarExcecaoAsync(client, "vacation",
            $"{segunda:yyyy-MM-dd}T08:00:00", $"{segunda:yyyy-MM-dd}T09:00:00", null);
        var fimInvalido = await CriarExcecaoAsync(client, "block",
            $"{segunda:yyyy-MM-dd}T09:00:00", $"{segunda:yyyy-MM-dd}T09:00:00", null);

        Assert.Equal(HttpStatusCode.BadRequest, tipoInvalido.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, fimInvalido.StatusCode);
        using var payload = JsonDocument.Parse(await tipoInvalido.Content.ReadAsStringAsync());
        Assert.Contains(payload.RootElement.GetProperty("errors").EnumerateArray(),
            erro => erro.GetProperty("field").GetString() == "Tipo");
    }

    [Fact]
    public async Task Deve_RemoverExcecao_QuandoDonoExcluirBloqueio()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var sessao = await CriarProfissionalAsync(client);
        Autenticar(client, sessao.AccessToken);
        var segunda = ProximaSegunda();
        var criada = await CriarExcecaoAsync(client, "day_off",
            $"{segunda:yyyy-MM-dd}T00:00:00", $"{segunda.AddDays(1):yyyy-MM-dd}T00:00:00", null);
        using var payloadCriada = JsonDocument.Parse(await criada.Content.ReadAsStringAsync());
        var excecaoId = payloadCriada.RootElement.GetProperty("id").GetGuid();

        var remocao = await client.DeleteAsync($"{MinhasExcecoesPath}/{excecaoId}");

        Assert.Equal(HttpStatusCode.NoContent, remocao.StatusCode);
        var leitura = await client.GetAsync(MinhasExcecoesPath);
        using var payload = JsonDocument.Parse(await leitura.Content.ReadAsStringAsync());
        Assert.Empty(payload.RootElement.GetProperty("itens").EnumerateArray());
        Assert.Equal(0, payload.RootElement.GetProperty("totalRegistros").GetInt32());
    }

    [Fact]
    public async Task Deve_RetornarNaoEncontrado_QuandoRemoverExcecaoDeOutroProfissionalOuInexistente()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var dono = await CriarProfissionalAsync(client);
        var outro = await CriarProfissionalAsync(client);
        var segunda = ProximaSegunda();

        Autenticar(client, dono.AccessToken);
        var criada = await CriarExcecaoAsync(client, "block",
            $"{segunda:yyyy-MM-dd}T09:00:00", $"{segunda:yyyy-MM-dd}T10:00:00", null);
        using var payloadCriada = JsonDocument.Parse(await criada.Content.ReadAsStringAsync());
        var excecaoId = payloadCriada.RootElement.GetProperty("id").GetGuid();

        client.DefaultRequestHeaders.Authorization = null;
        Autenticar(client, outro.AccessToken);
        var deOutro = await client.DeleteAsync($"{MinhasExcecoesPath}/{excecaoId}");
        var inexistente = await client.DeleteAsync($"{MinhasExcecoesPath}/{Guid.NewGuid()}");

        await VerificarErroAsync(deOutro, HttpStatusCode.NotFound, "excecao-nao-encontrada");
        await VerificarErroAsync(inexistente, HttpStatusCode.NotFound, "excecao-nao-encontrada");

        // A exceção do dono continua lá.
        client.DefaultRequestHeaders.Authorization = null;
        Autenticar(client, dono.AccessToken);
        var leitura = await client.GetAsync(MinhasExcecoesPath);
        using var payload = JsonDocument.Parse(await leitura.Content.ReadAsStringAsync());
        Assert.Single(payload.RootElement.GetProperty("itens").EnumerateArray());
    }

    // ── horários livres (público, só publicado) ──────────────────────────────────

    [Fact]
    public async Task Deve_GerarHorariosLivresDaGrade_QuandoVisitanteConsultarProfissionalPublicado()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var sessao = await CriarProfissionalPublicadoAsync(client);
        Autenticar(client, sessao.AccessToken);
        Assert.Equal(HttpStatusCode.OK,
            (await SalvarGradeAsync(client, 30, [(1, "08:00", "10:00")])).StatusCode);
        client.DefaultRequestHeaders.Authorization = null;

        var pagina = await ObterHorariosLivresAsync(client, sessao.UsuarioId, ProximaSegunda());

        Assert.Equal(4, pagina.Total);
        Assert.Equal(
            Inicial(Local(ProximaSegunda(), 8, 0)),
            Inicial(pagina.Inicio(0)));
        Assert.Equal(
            Inicial(Local(ProximaSegunda(), 9, 30)),
            Inicial(pagina.Inicio(3)));
    }

    [Fact]
    public async Task Deve_ExcluirPeriodoBloqueado_QuandoExcecaoCobrirParteDaGrade()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var sessao = await CriarProfissionalPublicadoAsync(client);
        Autenticar(client, sessao.AccessToken);
        var segunda = ProximaSegunda();
        Assert.Equal(HttpStatusCode.OK,
            (await SalvarGradeAsync(client, 30, [(1, "08:00", "10:00")])).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await CriarExcecaoAsync(client, "block",
            $"{segunda:yyyy-MM-dd}T09:00:00", $"{segunda:yyyy-MM-dd}T10:00:00", null)).StatusCode);
        client.DefaultRequestHeaders.Authorization = null;

        var pagina = await ObterHorariosLivresAsync(client, sessao.UsuarioId, segunda);

        Assert.Equal(2, pagina.Total);
        Assert.Equal(Inicial(Local(segunda, 8, 30)), Inicial(pagina.Inicio(1)));
    }

    [Fact]
    public async Task Deve_ReabrirHorarios_QuandoExcecaoForRemovida()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var sessao = await CriarProfissionalPublicadoAsync(client);
        Autenticar(client, sessao.AccessToken);
        var segunda = ProximaSegunda();
        Assert.Equal(HttpStatusCode.OK,
            (await SalvarGradeAsync(client, 30, [(1, "08:00", "10:00")])).StatusCode);
        var criada = await CriarExcecaoAsync(client, "day_off",
            $"{segunda:yyyy-MM-dd}T00:00:00", $"{segunda.AddDays(1):yyyy-MM-dd}T00:00:00", null);
        using var payloadCriada = JsonDocument.Parse(await criada.Content.ReadAsStringAsync());
        var excecaoId = payloadCriada.RootElement.GetProperty("id").GetGuid();
        Assert.Equal(HttpStatusCode.NoContent,
            (await client.DeleteAsync($"{MinhasExcecoesPath}/{excecaoId}")).StatusCode);
        client.DefaultRequestHeaders.Authorization = null;

        var pagina = await ObterHorariosLivresAsync(client, sessao.UsuarioId, segunda);

        Assert.Equal(4, pagina.Total);
    }

    [Fact]
    public async Task Deve_SeguirNovaGradeAposEdicao_QuandoProfissionalSalvarMudanca()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var sessao = await CriarProfissionalPublicadoAsync(client);
        Autenticar(client, sessao.AccessToken);
        Assert.Equal(HttpStatusCode.OK,
            (await SalvarGradeAsync(client, 30, [(1, "08:00", "10:00")])).StatusCode);
        Assert.Equal(HttpStatusCode.OK,
            (await SalvarGradeAsync(client, 30, [(1, "08:00", "09:00")])).StatusCode);
        client.DefaultRequestHeaders.Authorization = null;

        var pagina = await ObterHorariosLivresAsync(client, sessao.UsuarioId, ProximaSegunda());

        Assert.Equal(2, pagina.Total);
    }

    [Fact]
    public async Task Deve_RetornarPaginaVazia_QuandoPublicadoAindaNaoTemGrade()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var sessao = await CriarProfissionalPublicadoAsync(client);

        var pagina = await ObterHorariosLivresAsync(client, sessao.UsuarioId, ProximaSegunda());

        Assert.Equal(0, pagina.Total);
        Assert.Empty(pagina.Itens);
    }

    [Fact]
    public async Task Deve_RetornarNaoEncontradoUnico_QuandoProfissionalNaoPublicadoForConsultado()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var pendente = await CriarProfissionalAsync(client);
        var aprovadoSemLocal = await CriarProfissionalAsync(client);
        await AprovarCredenciamentoAsync(aprovadoSemLocal.UsuarioId);
        var segunda = ProximaSegunda();

        var doPendente = await ObterHorariosLivresRawAsync(client, pendente.UsuarioId, segunda);
        var doIncompleto = await ObterHorariosLivresRawAsync(client, aprovadoSemLocal.UsuarioId, segunda);
        var doInexistente = await ObterHorariosLivresRawAsync(client, Guid.NewGuid(), segunda);

        Assert.Equal(HttpStatusCode.NotFound, doPendente.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, doIncompleto.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, doInexistente.StatusCode);
        var corpoPendente = await doPendente.Content.ReadAsStringAsync();
        Assert.Equal(corpoPendente, await doIncompleto.Content.ReadAsStringAsync());
        Assert.Equal(corpoPendente, await doInexistente.Content.ReadAsStringAsync());
        Assert.Contains("perfil-nao-encontrado", corpoPendente);
    }

    [Fact]
    public async Task Deve_RejeitarPaginacaoInvalida_QuandoPaginaOuTamanhoForaDaPremissaV()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var sessao = await CriarProfissionalPublicadoAsync(client);

        var paginaZero = await client.GetAsync(
            $"{HorariosLivresPath(sessao.UsuarioId)}?pagina=0&tamanhoPagina=10");
        var tamanhoMaior = await client.GetAsync(
            $"{HorariosLivresPath(sessao.UsuarioId)}?pagina=1&tamanhoPagina=101");

        await VerificarErroAsync(paginaZero, HttpStatusCode.BadRequest, "paginacao-invalida");
        await VerificarErroAsync(tamanhoMaior, HttpStatusCode.BadRequest, "paginacao-invalida");
    }

    [Fact]
    public async Task Deve_LimitarJanelaAoHorizonte_QuandoInicioEstiverAlemDeSessentaDias()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var sessao = await CriarProfissionalPublicadoAsync(client);
        Autenticar(client, sessao.AccessToken);
        Assert.Equal(HttpStatusCode.OK,
            (await SalvarGradeAsync(client, 30, [(1, "08:00", "10:00"), (2, "08:00", "10:00"),
                (3, "08:00", "10:00"), (4, "08:00", "10:00"), (5, "08:00", "10:00"),
                (6, "08:00", "10:00"), (7, "08:00", "10:00")])).StatusCode);
        client.DefaultRequestHeaders.Authorization = null;

        var alemDoHorizonte = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(70));
        var pagina = await ObterHorariosLivresAsync(client, sessao.UsuarioId, alemDoHorizonte);

        Assert.Equal(0, pagina.Total);
    }

    [Fact]
    public async Task Deve_RejeitarJanelaInvertida_QuandoFimNaoPosteriorAoInicio()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var sessao = await CriarProfissionalPublicadoAsync(client);
        var segunda = ProximaSegunda();

        var resposta = await client.GetAsync(
            $"{HorariosLivresPath(sessao.UsuarioId)}?inicio={Uri.EscapeDataString(Inicial(Local(segunda.AddDays(1), 0, 0)))}" +
            $"&fim={Uri.EscapeDataString(Inicial(Local(segunda, 0, 0)))}");

        await VerificarErroAsync(resposta, HttpStatusCode.BadRequest, "periodo-invalido");
    }

    // ── helpers ──────────────────────────────────────────────────────────────────

    private sealed record PaginaHorarios(int Total, List<JsonElement> Itens)
    {
        public DateTimeOffset Inicio(int indice) => Itens[indice].GetProperty("inicio").GetDateTimeOffset();
    }

    private static string HorariosLivresPath(Guid professionalId) =>
        $"/api/profissionais/{professionalId}/horarios-livres";

    private static string Inicial(DateTimeOffset instante) =>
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

    private static async Task<HttpResponseMessage> CriarExcecaoAsync(
        HttpClient client, string tipo, string inicioLocal, string fimLocal, string? motivo)
    {
        var corpo = JsonSerializer.Serialize(new
        {
            tipo,
            inicioLocal,
            fimLocal,
            motivo,
        });
        return await client.PostAsync(
            MinhasExcecoesPath, new StringContent(corpo, Encoding.UTF8, "application/json"));
    }

    private async Task<PaginaHorarios> ObterHorariosLivresAsync(
        HttpClient client, Guid professionalId, DateOnly dia)
    {
        var inicio = Inicial(Local(dia, 0, 0));
        var fim = Inicial(Local(dia.AddDays(1), 0, 0));
        var resposta = await client.GetAsync(
            $"{HorariosLivresPath(professionalId)}?inicio={Uri.EscapeDataString(inicio)}&fim={Uri.EscapeDataString(fim)}");
        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        using var payload = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        return new PaginaHorarios(
            payload.RootElement.GetProperty("totalRegistros").GetInt32(),
            payload.RootElement.GetProperty("itens").EnumerateArray().Select(item => item.Clone()).ToList());
    }

    private static async Task<HttpResponseMessage> ObterHorariosLivresRawAsync(
        HttpClient client, Guid professionalId, DateOnly dia)
    {
        var inicio = Inicial(Local(dia, 0, 0));
        var fim = Inicial(Local(dia.AddDays(1), 0, 0));
        return await client.GetAsync(
            $"{HorariosLivresPath(professionalId)}?inicio={Uri.EscapeDataString(inicio)}&fim={Uri.EscapeDataString(fim)}");
    }

    private static async Task VerificarErroAsync(HttpResponseMessage resposta, HttpStatusCode esperado, string tipo)
    {
        Assert.Equal(esperado, resposta.StatusCode);
        Assert.Equal("application/problem+json", resposta.Content.Headers.ContentType?.MediaType);
        using var payload = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        Assert.Equal(tipo, payload.RootElement.GetProperty("type").GetString());
    }

    private async Task<SessaoCapturada> CriarProfissionalAsync(HttpClient client, string? email = null)
    {
        var specialtyId = await BuscarSpecialtyIdPorCodeAsync("cardiology");
        email ??= $"dra-{Guid.NewGuid():N}@exemplo.com";
        var corpo = JsonSerializer.Serialize(new
        {
            nome = "Dra. Ana Souza",
            email,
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

    private async Task<SessaoCapturada> CriarProfissionalPublicadoAsync(HttpClient client)
    {
        var sessao = await CriarProfissionalAsync(client);
        await AprovarCredenciamentoAsync(sessao.UsuarioId);
        await InserirLocalAsync(sessao.UsuarioId, "Campo Grande");
        return sessao;
    }

    private async Task<string> CadastrarPacienteEObterTokenAsync(HttpClient client)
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
        return payload.RootElement.GetProperty("accessToken").GetString()!;
    }

    private async Task<Guid> InserirExcecaoSeedAsync(Guid professionalId, DateTime inicioUtc, DateTime fimUtc)
    {
        await using var connection = new NpgsqlConnection(_postgres.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            """
            INSERT INTO availability_exceptions (professional_id, exception_type, starts_at, ends_at)
            VALUES (@professional_id, 'block', @inicio, @fim)
            RETURNING id
            """, connection);
        command.Parameters.AddWithValue("professional_id", professionalId);
        command.Parameters.AddWithValue("inicio", DateTime.SpecifyKind(inicioUtc, DateTimeKind.Utc));
        command.Parameters.AddWithValue("fim", DateTime.SpecifyKind(fimUtc, DateTimeKind.Utc));
        var id = await command.ExecuteScalarAsync();
        return (Guid)id!;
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

    private sealed record SessaoCapturada(string AccessToken, Guid UsuarioId);
}
