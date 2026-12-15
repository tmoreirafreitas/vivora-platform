using System.Net;
using System.Text.Json;

namespace Vivora.IntegrationTests;

/// <summary>
/// HU-014 — pedido de exames pelo profissional com vínculo: nasce a qualquer momento do
/// vínculo, com exames obrigatórios (até 2.000) e instruções opcionais (até 4.000), e entra
/// no prontuário identificado por autor e data (AC1). Sem vínculo — ou paciente inexistente —,
/// o mesmo 404 do prontuário (AC3). Só o autor lê o pedido avulso e o edita.
/// </summary>
[Collection("vivora-api")]
public sealed class PedidoExamesIntegrationTests
{
    private readonly VivoraPostgresFixture _postgres;

    public PedidoExamesIntegrationTests(VivoraPostgresFixture postgres) => _postgres = postgres;

    private static string PedidosPath(Guid pacienteId) => $"{CenarioClinico.ProntuarioPath(pacienteId)}/pedidos-exames";

    private static string PedidoPath(Guid pacienteId, Guid pedidoId) => $"{PedidosPath(pacienteId)}/{pedidoId}";

    [Fact]
    public async Task Deve_CriarPedidoComAutorEData_QuandoProfissionalTemVinculo()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var cenario = new CenarioClinico(client, _postgres.ConnectionString);
        var (profissional, paciente, _) = await cenario.CriarVinculoAsync();

        cenario.Autenticar(profissional);
        var resposta = await client.PostAsync(PedidosPath(paciente.UsuarioId), CenarioClinico.Json(new
        {
            exames = "  Hemograma completo; glicemia de jejum.  ",
            instrucoes = "Jejum de 8 horas.",
        }));

        Assert.Equal(HttpStatusCode.Created, resposta.StatusCode);
        using var payload = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        var raiz = payload.RootElement;
        Assert.NotEqual(Guid.Empty, raiz.GetProperty("id").GetGuid());
        Assert.Equal(paciente.UsuarioId, raiz.GetProperty("pacienteId").GetGuid());
        Assert.Equal(profissional.UsuarioId, raiz.GetProperty("autorId").GetGuid());
        Assert.Equal("Hemograma completo; glicemia de jejum.", raiz.GetProperty("exames").GetString());
        Assert.Equal("Jejum de 8 horas.", raiz.GetProperty("instrucoes").GetString());
        var criadoEm = raiz.GetProperty("criadoEm").GetDateTimeOffset();
        Assert.True(criadoEm > DateTimeOffset.UtcNow.AddMinutes(-5), "data do pedido é o instante da criação");
    }

    [Fact]
    public async Task Deve_CriarPedidoSemInstrucoes_QuandoInstrucoesAusentes()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var cenario = new CenarioClinico(client, _postgres.ConnectionString);
        var (profissional, paciente, _) = await cenario.CriarVinculoAsync();

        cenario.Autenticar(profissional);
        var resposta = await client.PostAsync(
            PedidosPath(paciente.UsuarioId), CenarioClinico.Json(new { exames = "Raio X de tórax." }));

        Assert.Equal(HttpStatusCode.Created, resposta.StatusCode);
        using var payload = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        Assert.Equal(JsonValueKind.Null, payload.RootElement.GetProperty("instrucoes").ValueKind);
    }

    [Fact]
    public async Task Deve_NegarCriacao_QuandoProfissionalNaoTemVinculo()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var cenario = new CenarioClinico(client, _postgres.ConnectionString);
        var (_, paciente, _) = await cenario.CriarVinculoAsync();
        var semVinculo = await cenario.CriarProfissionalPublicadoComGradeAsync("Dr. Breno Lima");

        cenario.Autenticar(semVinculo);
        var resposta = await client.PostAsync(
            PedidosPath(paciente.UsuarioId), CenarioClinico.Json(new { exames = "Hemograma." }));

        await CenarioClinico.VerificarErroAsync(resposta, HttpStatusCode.NotFound, "prontuario-nao-encontrado");
    }

    [Fact]
    public async Task Deve_NegarCriacao_QuandoPacienteNaoExiste()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var cenario = new CenarioClinico(client, _postgres.ConnectionString);
        var profissional = await cenario.CriarProfissionalPublicadoComGradeAsync("Dra. Ana Souza");

        cenario.Autenticar(profissional);
        var resposta = await client.PostAsync(
            PedidosPath(Guid.CreateVersion7()), CenarioClinico.Json(new { exames = "Hemograma." }));

        await CenarioClinico.VerificarErroAsync(resposta, HttpStatusCode.NotFound, "prontuario-nao-encontrado");
    }

    [Theory]
    [InlineData("", null, "exames")]
    [InlineData("   ", null, "exames")]
    [InlineData(null, null, "exames")]
    [InlineData("x2001", null, "exames")]
    [InlineData("Hemograma.", "x4001", "instrucoes")]
    public async Task Deve_RejeitarPedido_QuandoTextosForaDosLimites(string? exames, string? instrucoes, string campo)
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var cenario = new CenarioClinico(client, _postgres.ConnectionString);
        var (profissional, paciente, _) = await cenario.CriarVinculoAsync();

        cenario.Autenticar(profissional);
        var resposta = await client.PostAsync(PedidosPath(paciente.UsuarioId), CenarioClinico.Json(new
        {
            exames = Expandir(exames),
            instrucoes = Expandir(instrucoes),
        }));

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
        using var payload = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        Assert.Contains(payload.RootElement.GetProperty("errors").EnumerateArray(),
            erro => string.Equals(erro.GetProperty("field").GetString(), campo, StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task Deve_RetornarNaoAutorizado_QuandoVisitanteCriaPedido()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();

        var resposta = await client.PostAsync(
            PedidosPath(Guid.CreateVersion7()), CenarioClinico.Json(new { exames = "Hemograma." }));

        Assert.Equal(HttpStatusCode.Unauthorized, resposta.StatusCode);
    }

    [Fact]
    public async Task Deve_RetornarProibido_QuandoPacienteCriaPedido()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var cenario = new CenarioClinico(client, _postgres.ConnectionString);
        var paciente = await cenario.CadastrarPacienteAsync();

        cenario.Autenticar(paciente);
        var resposta = await client.PostAsync(
            PedidosPath(paciente.UsuarioId), CenarioClinico.Json(new { exames = "Hemograma." }));

        Assert.Equal(HttpStatusCode.Forbidden, resposta.StatusCode);
    }

    [Fact]
    public async Task Deve_AbrirEEditarPedidoNoLugar_QuandoAutorSalvaNovosTextos()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var cenario = new CenarioClinico(client, _postgres.ConnectionString);
        var (profissional, paciente, _) = await cenario.CriarVinculoAsync();
        cenario.Autenticar(profissional);
        var pedidoId = await CriarPedidoAsync(client, paciente.UsuarioId, "Hemograma.", "Jejum de 8 horas.");

        var aberto = await client.GetAsync(PedidoPath(paciente.UsuarioId, pedidoId));
        Assert.Equal(HttpStatusCode.OK, aberto.StatusCode);
        using (var payloadAberto = JsonDocument.Parse(await aberto.Content.ReadAsStringAsync()))
        {
            Assert.Equal("Hemograma.", payloadAberto.RootElement.GetProperty("exames").GetString());
            Assert.Equal("Jejum de 8 horas.", payloadAberto.RootElement.GetProperty("instrucoes").GetString());
        }

        var editado = await client.PutAsync(PedidoPath(paciente.UsuarioId, pedidoId),
            CenarioClinico.Json(new { exames = "  Hemograma e TSH.  ", instrucoes = "   " }));

        Assert.Equal(HttpStatusCode.OK, editado.StatusCode);
        var relido = await client.GetAsync(PedidoPath(paciente.UsuarioId, pedidoId));
        using var payload = JsonDocument.Parse(await relido.Content.ReadAsStringAsync());
        Assert.Equal(pedidoId, payload.RootElement.GetProperty("id").GetGuid());
        Assert.Equal("Hemograma e TSH.", payload.RootElement.GetProperty("exames").GetString());
        Assert.Equal(JsonValueKind.Null, payload.RootElement.GetProperty("instrucoes").ValueKind);
        Assert.True(payload.RootElement.GetProperty("atualizadoEm").GetDateTimeOffset()
            >= payload.RootElement.GetProperty("criadoEm").GetDateTimeOffset());
    }

    [Fact]
    public async Task Deve_NegarLeituraEEdicaoAvulsas_QuandoProfissionalVinculadoNaoEAutor()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var cenario = new CenarioClinico(client, _postgres.ConnectionString);
        var (autora, paciente, _) = await cenario.CriarVinculoAsync();
        var outro = await cenario.CriarProfissionalPublicadoComGradeAsync("Dr. Breno Lima");
        await cenario.CriarConsultaRealizadaAsync(
            paciente, outro, CenarioClinico.Local(CenarioClinico.ProximaSegunda(), 9, 0));
        cenario.Autenticar(autora);
        var pedidoId = await CriarPedidoAsync(client, paciente.UsuarioId, "Hemograma.", null);

        cenario.Autenticar(outro);
        var leitura = await client.GetAsync(PedidoPath(paciente.UsuarioId, pedidoId));
        var edicao = await client.PutAsync(PedidoPath(paciente.UsuarioId, pedidoId),
            CenarioClinico.Json(new { exames = "Texto de outro autor." }));

        await CenarioClinico.VerificarErroAsync(leitura, HttpStatusCode.NotFound, "pedido-exames-nao-encontrado");
        await CenarioClinico.VerificarErroAsync(edicao, HttpStatusCode.NotFound, "pedido-exames-nao-encontrado");
        cenario.Autenticar(autora);
        using var payload = JsonDocument.Parse(
            await client.GetStringAsync(PedidoPath(paciente.UsuarioId, pedidoId)));
        Assert.Equal("Hemograma.", payload.RootElement.GetProperty("exames").GetString());
    }

    [Fact]
    public async Task Deve_NegarLeituraAvulsa_QuandoPedidoNaoPertenceAoPacienteDoCaminho()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var cenario = new CenarioClinico(client, _postgres.ConnectionString);
        var (profissional, paciente, _) = await cenario.CriarVinculoAsync();
        cenario.Autenticar(profissional);
        var pedidoId = await CriarPedidoAsync(client, paciente.UsuarioId, "Hemograma.", null);

        var resposta = await client.GetAsync(PedidoPath(Guid.CreateVersion7(), pedidoId));

        await CenarioClinico.VerificarErroAsync(resposta, HttpStatusCode.NotFound, "pedido-exames-nao-encontrado");
    }

    [Fact]
    public async Task Deve_RejeitarEdicao_QuandoExamesFicamEmBranco()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var cenario = new CenarioClinico(client, _postgres.ConnectionString);
        var (profissional, paciente, _) = await cenario.CriarVinculoAsync();
        cenario.Autenticar(profissional);
        var pedidoId = await CriarPedidoAsync(client, paciente.UsuarioId, "Hemograma.", null);

        var resposta = await client.PutAsync(PedidoPath(paciente.UsuarioId, pedidoId),
            CenarioClinico.Json(new { exames = "  " }));

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
    }

    [Fact]
    public async Task Deve_IntercalarPedidosERegistrosEmOrdemCronologica_QuandoProntuarioEAberto()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var cenario = new CenarioClinico(client, _postgres.ConnectionString);
        var (profissional, paciente, consulta1) = await cenario.CriarVinculoAsync();
        var consulta2 = await cenario.CriarConsultaRealizadaAsync(
            paciente, profissional, CenarioClinico.Local(CenarioClinico.ProximaSegunda(), 9, 0));
        cenario.Autenticar(profissional);
        await CriarRegistroAsync(client, consulta1, "Primeiro registro.");
        var pedidoId = await CriarPedidoAsync(client, paciente.UsuarioId, "Hemograma.", "Jejum de 8 horas.");
        await CriarRegistroAsync(client, consulta2, "Segundo registro.");

        var resposta = await client.GetAsync(CenarioClinico.ProntuarioPath(paciente.UsuarioId));

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        using var payload = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        Assert.Equal(3, payload.RootElement.GetProperty("totalRegistros").GetInt32());
        var itens = payload.RootElement.GetProperty("itens").EnumerateArray().ToList();
        Assert.Equal(["registro", "pedido-exames", "registro"],
            itens.Select(item => item.GetProperty("tipo").GetString()));
        Assert.Equal("Primeiro registro.", itens[0].GetProperty("conteudo").GetString());
        Assert.Equal(consulta1, itens[0].GetProperty("consultaId").GetGuid());

        var pedido = itens[1];
        Assert.Equal(pedidoId, pedido.GetProperty("id").GetGuid());
        Assert.Equal(profissional.UsuarioId, pedido.GetProperty("autorId").GetGuid());
        Assert.Equal("Dra. Ana Souza", pedido.GetProperty("autorNome").GetString());
        Assert.Equal("Hemograma.", pedido.GetProperty("exames").GetString());
        Assert.Equal("Jejum de 8 horas.", pedido.GetProperty("instrucoes").GetString());
        Assert.Equal(JsonValueKind.Null, pedido.GetProperty("consultaId").ValueKind);
        Assert.Equal(JsonValueKind.Null, pedido.GetProperty("conteudo").ValueKind);

        var criadosEm = itens.Select(item => item.GetProperty("criadoEm").GetDateTimeOffset()).ToList();
        Assert.Equal(criadosEm.Order(), criadosEm);
    }

    [Fact]
    public async Task Deve_PaginarTimelineUnicaNoServidor_QuandoLeitorPedePaginaMenor()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var cenario = new CenarioClinico(client, _postgres.ConnectionString);
        var (profissional, paciente, consulta) = await cenario.CriarVinculoAsync();
        cenario.Autenticar(profissional);
        await CriarPedidoAsync(client, paciente.UsuarioId, "Primeiro pedido.", null);
        await CriarRegistroAsync(client, consulta, "Registro do meio.");
        await CriarPedidoAsync(client, paciente.UsuarioId, "Último pedido.", null);

        using var pagina2 = JsonDocument.Parse(await client.GetStringAsync(
            $"{CenarioClinico.ProntuarioPath(paciente.UsuarioId)}?pagina=2&tamanhoPagina=2"));

        Assert.Equal(3, pagina2.RootElement.GetProperty("totalRegistros").GetInt32());
        Assert.False(pagina2.RootElement.GetProperty("temProximaPagina").GetBoolean());
        var unico = Assert.Single(pagina2.RootElement.GetProperty("itens").EnumerateArray());
        Assert.Equal("Último pedido.", unico.GetProperty("exames").GetString());
    }

    [Fact]
    public async Task Deve_MostrarPedidoAOutroProfissionalComVinculo_QuandoEleAbreOProntuario()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var cenario = new CenarioClinico(client, _postgres.ConnectionString);
        var (autora, paciente, _) = await cenario.CriarVinculoAsync();
        var outro = await cenario.CriarProfissionalPublicadoComGradeAsync("Dr. Breno Lima");
        await cenario.CriarConsultaRealizadaAsync(
            paciente, outro, CenarioClinico.Local(CenarioClinico.ProximaSegunda(), 9, 0));
        cenario.Autenticar(autora);
        await CriarPedidoAsync(client, paciente.UsuarioId, "Ecocardiograma.", null);

        cenario.Autenticar(outro);
        using var payload = JsonDocument.Parse(
            await client.GetStringAsync(CenarioClinico.ProntuarioPath(paciente.UsuarioId)));

        var pedido = Assert.Single(payload.RootElement.GetProperty("itens").EnumerateArray());
        Assert.Equal("pedido-exames", pedido.GetProperty("tipo").GetString());
        Assert.Equal("Dra. Ana Souza", pedido.GetProperty("autorNome").GetString());
        Assert.Equal("Ecocardiograma.", pedido.GetProperty("exames").GetString());
    }

    [Fact]
    public async Task Deve_SomarPedidosNaContagemDoProntuario_QuandoProfissionalListaMeusPacientes()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var cenario = new CenarioClinico(client, _postgres.ConnectionString);
        var (profissional, paciente, consulta) = await cenario.CriarVinculoAsync();
        cenario.Autenticar(profissional);
        await CriarRegistroAsync(client, consulta, "Registro.");
        await CriarPedidoAsync(client, paciente.UsuarioId, "Hemograma.", null);

        using var payload = JsonDocument.Parse(await client.GetStringAsync("/api/profissionais/meus-pacientes"));

        var item = Assert.Single(payload.RootElement.GetProperty("itens").EnumerateArray());
        Assert.Equal(2, item.GetProperty("totalRegistros").GetInt32());
    }

    private static async Task CriarRegistroAsync(HttpClient client, Guid consultaId, string conteudo) =>
        Assert.Equal(HttpStatusCode.Created, (await client.PostAsync(
            CenarioClinico.RegistroPath(consultaId), CenarioClinico.Json(new { conteudo }))).StatusCode);

    private static async Task<Guid> CriarPedidoAsync(HttpClient client, Guid pacienteId, string exames, string? instrucoes)
    {
        var resposta = await client.PostAsync(PedidosPath(pacienteId), CenarioClinico.Json(new { exames, instrucoes }));
        Assert.Equal(HttpStatusCode.Created, resposta.StatusCode);
        using var payload = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        return payload.RootElement.GetProperty("id").GetGuid();
    }

    /// <summary>"x2001" vira 2.001 caracteres: o teto aparece no dado, sem literal gigante.</summary>
    private static string? Expandir(string? texto) =>
        texto is not null && texto.StartsWith('x') && int.TryParse(texto[1..], out var tamanho)
            ? new string('a', tamanho)
            : texto;
}
