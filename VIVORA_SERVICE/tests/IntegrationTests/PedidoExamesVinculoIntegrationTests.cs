using System.Net;
using System.Text.Json;

namespace Vivora.IntegrationTests;

/// <summary>
/// HU-015 AC4 — pedido de exames vinculado a um atendimento: ao criar, o profissional pode
/// indicar uma consulta realizada do próprio par (ele e o paciente do caminho). Consulta de
/// outro par — ou inexistente — devolve o 404 tipado sem confirmar existência; consulta ainda
/// não realizada, 409. O vínculo nasce com o pedido e a edição não o altera; o prontuário
/// mostra o atendimento de origem do pedido vinculado.
/// </summary>
[Collection("vivora-api")]
public sealed class PedidoExamesVinculoIntegrationTests
{
    private readonly VivoraPostgresFixture _postgres;

    public PedidoExamesVinculoIntegrationTests(VivoraPostgresFixture postgres) => _postgres = postgres;

    private static string PedidosPath(Guid pacienteId) => $"{CenarioClinico.ProntuarioPath(pacienteId)}/pedidos-exames";

    [Fact]
    public async Task Deve_VincularPedidoAoAtendimento_QuandoConsultaRealizadaDoPar()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var cenario = new CenarioClinico(client, _postgres.ConnectionString);
        var (profissional, paciente, consultaId) = await cenario.CriarVinculoAsync();

        cenario.Autenticar(profissional);
        var resposta = await client.PostAsync(PedidosPath(paciente.UsuarioId), CenarioClinico.Json(new
        {
            exames = "Hemograma completo.",
            consultaId,
        }));

        Assert.Equal(HttpStatusCode.Created, resposta.StatusCode);
        using var criado = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        Assert.Equal(consultaId, criado.RootElement.GetProperty("consultaId").GetGuid());

        var prontuario = await client.GetAsync(CenarioClinico.ProntuarioPath(paciente.UsuarioId));
        using var payload = JsonDocument.Parse(await prontuario.Content.ReadAsStringAsync());
        var pedido = payload.RootElement.GetProperty("itens").EnumerateArray()
            .Single(item => item.GetProperty("tipo").GetString() == "pedido-exames");
        Assert.Equal(consultaId, pedido.GetProperty("consultaId").GetGuid());
        Assert.Equal(
            CenarioClinico.Local(CenarioClinico.ProximaSegunda(), 8, 0),
            pedido.GetProperty("consultaInicio").GetDateTimeOffset());
    }

    [Fact]
    public async Task Deve_CriarPedidoAvulso_QuandoConsultaNaoInformada()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var cenario = new CenarioClinico(client, _postgres.ConnectionString);
        var (profissional, paciente, _) = await cenario.CriarVinculoAsync();

        cenario.Autenticar(profissional);
        var resposta = await client.PostAsync(
            PedidosPath(paciente.UsuarioId), CenarioClinico.Json(new { exames = "Hemograma." }));

        Assert.Equal(HttpStatusCode.Created, resposta.StatusCode);
        using var payload = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        Assert.Equal(JsonValueKind.Null, payload.RootElement.GetProperty("consultaId").ValueKind);
    }

    [Fact]
    public async Task Deve_NegarVinculo_QuandoConsultaEDeOutroProfissional()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var cenario = new CenarioClinico(client, _postgres.ConnectionString);
        var (_, paciente, consultaAlheia) = await cenario.CriarVinculoAsync("Dra. Ana Souza", hora: 8);
        var outro = await cenario.CriarProfissionalPublicadoComGradeAsync("Dr. Breno Lima");
        await cenario.CriarConsultaRealizadaAsync(paciente, outro, CenarioClinico.Local(CenarioClinico.ProximaSegunda(), 9, 0));

        cenario.Autenticar(outro);
        var resposta = await client.PostAsync(PedidosPath(paciente.UsuarioId), CenarioClinico.Json(new
        {
            exames = "Hemograma.",
            consultaId = consultaAlheia,
        }));

        await CenarioClinico.VerificarErroAsync(resposta, HttpStatusCode.NotFound, "consulta-nao-encontrada");
    }

    [Fact]
    public async Task Deve_NegarVinculo_QuandoConsultaInexistente()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var cenario = new CenarioClinico(client, _postgres.ConnectionString);
        var (profissional, paciente, _) = await cenario.CriarVinculoAsync();

        cenario.Autenticar(profissional);
        var resposta = await client.PostAsync(PedidosPath(paciente.UsuarioId), CenarioClinico.Json(new
        {
            exames = "Hemograma.",
            consultaId = Guid.NewGuid(),
        }));

        await CenarioClinico.VerificarErroAsync(resposta, HttpStatusCode.NotFound, "consulta-nao-encontrada");
    }

    [Fact]
    public async Task Deve_RecusarVinculo_QuandoConsultaDoParAindaNaoFoiRealizada()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var cenario = new CenarioClinico(client, _postgres.ConnectionString);
        var (profissional, paciente, _) = await cenario.CriarVinculoAsync();
        var agendada = await cenario.AgendarAsync(
            paciente, profissional.UsuarioId, CenarioClinico.Local(CenarioClinico.ProximaSegunda(), 9, 0));

        cenario.Autenticar(profissional);
        var resposta = await client.PostAsync(PedidosPath(paciente.UsuarioId), CenarioClinico.Json(new
        {
            exames = "Hemograma.",
            consultaId = agendada,
        }));

        await CenarioClinico.VerificarErroAsync(resposta, HttpStatusCode.Conflict, "consulta-nao-realizada");
    }

    [Fact]
    public async Task Deve_PreservarVinculo_QuandoAutorEditaOPedido()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var cenario = new CenarioClinico(client, _postgres.ConnectionString);
        var (profissional, paciente, consultaId) = await cenario.CriarVinculoAsync();
        cenario.Autenticar(profissional);
        var criado = await client.PostAsync(PedidosPath(paciente.UsuarioId), CenarioClinico.Json(new
        {
            exames = "Hemograma.",
            consultaId,
        }));
        using var criadoPayload = JsonDocument.Parse(await criado.Content.ReadAsStringAsync());
        var pedidoId = criadoPayload.RootElement.GetProperty("id").GetGuid();

        var edicao = await client.PutAsync(
            $"{PedidosPath(paciente.UsuarioId)}/{pedidoId}",
            CenarioClinico.Json(new { exames = "Glicemia de jejum." }));
        var leitura = await client.GetAsync($"{PedidosPath(paciente.UsuarioId)}/{pedidoId}");

        Assert.Equal(HttpStatusCode.OK, edicao.StatusCode);
        using var payload = JsonDocument.Parse(await leitura.Content.ReadAsStringAsync());
        Assert.Equal(consultaId, payload.RootElement.GetProperty("consultaId").GetGuid());
        Assert.Equal("Glicemia de jejum.", payload.RootElement.GetProperty("exames").GetString());
    }
}
