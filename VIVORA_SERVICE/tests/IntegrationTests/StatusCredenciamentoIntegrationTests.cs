using System.Net;
using System.Text;
using System.Text.Json;
using Npgsql;

namespace Vivora.IntegrationTests;

/// <summary>
/// AC4 (HU-003): o profissional pendente de validação vê o próprio status na plataforma pelo
/// endpoint dedicado de Profiles — a sessão de Identity não carrega credenciamento (fronteira
/// de módulo). A consulta é só do próprio dono (o profissional vem do access JWT, nunca de
/// parâmetro — IDOR estruturalmente impossível) e exige o papel profissional na borda
/// (ADR-0007 item 7a): paciente recebe 403, visitante sem access recebe 401. O perfil NÃO
/// aparece na busca enquanto pending — a publicação é derivada de approved (HU-005/HU-006);
/// aqui se prova o outro lado: o dono enxerga o pending.
/// </summary>
[Collection("vivora-api")]
public sealed class StatusCredenciamentoIntegrationTests
{
    private const string CadastroProfissionalPath = "/api/profissionais";
    private const string CadastroPacientePath = "/api/identidade/pacientes";
    private const string CredenciamentoAtualPath = "/api/profissionais/credenciamento-atual";

    private readonly VivoraPostgresFixture _postgres;

    public StatusCredenciamentoIntegrationTests(VivoraPostgresFixture postgres) => _postgres = postgres;

    [Fact]
    public async Task Deve_DevolverStatusPendenteDoProprioProfissional_QuandoConsultaComAccessDeProfissional()
    {
        var email = $"status-{Guid.NewGuid():N}@exemplo.com";
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var accessToken = await CadastrarProfissionalAsync(client, email, "CRM", "123456-MS");

        var resposta = await ConsultarCredenciamentoAsync(client, accessToken);

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        using var payload = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        var raiz = payload.RootElement;
        Assert.Equal("pending", raiz.GetProperty("statusCredenciamento").GetString());
        Assert.Equal("CRM", raiz.GetProperty("nomeConselho").GetString());
        Assert.Equal("123456-MS", raiz.GetProperty("registroConselho").GetString());
        Assert.False(string.IsNullOrWhiteSpace(raiz.GetProperty("enviadoEm").GetString()));
    }

    [Fact]
    public async Task Deve_NegarConsulta_QuandoUsuarioForPaciente()
    {
        var email = $"status-paciente-{Guid.NewGuid():N}@exemplo.com";
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var accessToken = await CadastrarPacienteAsync(client, email);

        var resposta = await ConsultarCredenciamentoAsync(client, accessToken);

        Assert.Equal(HttpStatusCode.Forbidden, resposta.StatusCode);
    }

    [Fact]
    public async Task Deve_NegarConsultaSemAccess_QuandoRequisicaoForAnonima()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();

        var resposta = await client.GetAsync(CredenciamentoAtualPath);

        Assert.Equal(HttpStatusCode.Unauthorized, resposta.StatusCode);
    }

    [Fact]
    public async Task Deve_DevolverProprioCredenciamento_QuandoDoisProfissionaisConsultaremOsSeusStatus()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var accessA = await CadastrarProfissionalAsync(
            client, $"status-a-{Guid.NewGuid():N}@exemplo.com", "CRM", "111111-MS");
        var accessB = await CadastrarProfissionalAsync(
            client, $"status-b-{Guid.NewGuid():N}@exemplo.com", "CRP", "222222-SP");

        var respostaB = await ConsultarCredenciamentoAsync(client, accessB);

        Assert.Equal(HttpStatusCode.OK, respostaB.StatusCode);
        using var payload = JsonDocument.Parse(await respostaB.Content.ReadAsStringAsync());
        var raiz = payload.RootElement;
        Assert.Equal("CRP", raiz.GetProperty("nomeConselho").GetString());
        Assert.Equal("222222-SP", raiz.GetProperty("registroConselho").GetString());
        _ = accessA;
    }

    private async Task<string> CadastrarProfissionalAsync(
        HttpClient client, string email, string nomeConselho, string registroConselho)
    {
        var cardiologiaId = await BuscarSpecialtyIdPorCodeAsync("cardiology");
        var corpo = JsonSerializer.Serialize(new
        {
            nome = "Dra. Ana Souza",
            email,
            senha = "senha-forte-123",
            nomeConselho,
            registroConselho,
            especialidades = new[] { cardiologiaId },
        });
        var resposta = await client.PostAsync(
            CadastroProfissionalPath, new StringContent(corpo, Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.Created, resposta.StatusCode);
        return await LerAccessTokenAsync(resposta);
    }

    private static async Task<string> CadastrarPacienteAsync(HttpClient client, string email)
    {
        var corpo = JsonSerializer.Serialize(new { nome = "Paciente Teste", email, senha = "senha-forte-123" });
        var resposta = await client.PostAsync(
            CadastroPacientePath, new StringContent(corpo, Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.Created, resposta.StatusCode);
        return await LerAccessTokenAsync(resposta);
    }

    private static async Task<string> LerAccessTokenAsync(HttpResponseMessage resposta)
    {
        using var payload = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        return payload.RootElement.GetProperty("accessToken").GetString()!;
    }

    private static async Task<HttpResponseMessage> ConsultarCredenciamentoAsync(
        HttpClient client, string? accessToken)
    {
        var pedido = new HttpRequestMessage(HttpMethod.Get, CredenciamentoAtualPath);
        if (accessToken is not null)
            pedido.Headers.Authorization =
                new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", accessToken);
        return await client.SendAsync(pedido);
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
