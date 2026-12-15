using System.Net;
using System.Text;
using System.Text.Json;
using Npgsql;

namespace Vivora.IntegrationTests;

/// <summary>
/// AC4 (HU-003) + ADR-0007 item 7: o profissional pendente de validação usa a plataforma —
/// entra com e-mail e senha, renova a sessão pelo refresh rotativo e resolve a sessão atual
/// pelo access JWT, sempre com o papel profissional declarado pela âncora professionals
/// (decisão M4). Credencial errada recebe o mesmo erro genérico do paciente (SEG-A11) — a
/// pendência do credenciamento não bloqueia a autenticação (ADR-0007, impacto HU-003).
/// </summary>
[Collection("vivora-api")]
public sealed class AcessoProfissionalIntegrationTests
{
    private const string CadastroProfissionalPath = "/api/profissionais";
    private const string SessoesPath = "/api/identidade/sessoes";
    private const string RenovacaoPath = "/api/identidade/sessoes/renovacao";
    private const string AtualPath = "/api/identidade/sessoes/atual";

    private readonly VivoraPostgresFixture _postgres;

    public AcessoProfissionalIntegrationTests(VivoraPostgresFixture postgres) => _postgres = postgres;

    [Fact]
    public async Task Deve_AutenticarProfissionalPendente_QuandoCredenciaisEstiveremCorretas()
    {
        var email = $"login-{Guid.NewGuid():N}@exemplo.com";
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        await CadastrarProfissionalAsync(client, email);

        var resposta = await EntrarAsync(client, email, "senha-forte-123");

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        using var payload = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        var raiz = payload.RootElement;
        var usuario = raiz.GetProperty("usuario");
        Assert.Equal(email, usuario.GetProperty("email").GetString());
        Assert.Equal("profissional", usuario.GetProperty("papel").GetString());

        // O access JWT carrega o papel mínimo (SEG-A03): role=profissional no payload.
        var accessToken = raiz.GetProperty("accessToken").GetString()!;
        Assert.Equal("profissional", LerClaim(accessToken, "role"));
        Assert.DoesNotContain("\"email\"", LerPayload(accessToken));
    }

    [Fact]
    public async Task Deve_NegarLoginComSenhaErrada_QuandoProfissionalInformarCredencialIncorreta()
    {
        var email = $"login-errado-{Guid.NewGuid():N}@exemplo.com";
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        await CadastrarProfissionalAsync(client, email);

        var resposta = await EntrarAsync(client, email, "senha-errada-999");

        Assert.Equal("application/problem+json", resposta.Content.Headers.ContentType?.MediaType);
        using var payload = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        Assert.Equal("credenciais-invalidas", payload.RootElement.GetProperty("type").GetString());
    }

    [Fact]
    public async Task Deve_RenovarSessaoDoProfissional_QuandoRefreshForApresentadoNoCookie()
    {
        var email = $"renovar-{Guid.NewGuid():N}@exemplo.com";
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var cadastro = await CadastrarProfissionalAsync(client, email);
        var (valorRefresh, _) = LerCookieRefresh(cadastro);
        Assert.NotNull(valorRefresh);

        var renovacao = await RenovarAsync(client, valorRefresh!);

        Assert.Equal(HttpStatusCode.OK, renovacao.StatusCode);
        using var payload = JsonDocument.Parse(await renovacao.Content.ReadAsStringAsync());
        Assert.Equal("profissional",
            payload.RootElement.GetProperty("usuario").GetProperty("papel").GetString());
    }

    [Fact]
    public async Task Deve_ResolverSessaoAtualDoProfissional_QuandoAccessForValido()
    {
        var email = $"atual-{Guid.NewGuid():N}@exemplo.com";
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var cadastro = await CadastrarProfissionalAsync(client, email);
        using var payloadCadastro = JsonDocument.Parse(await cadastro.Content.ReadAsStringAsync());
        var accessToken = payloadCadastro.RootElement.GetProperty("accessToken").GetString()!;

        var pedido = new HttpRequestMessage(HttpMethod.Get, AtualPath);
        pedido.Headers.Authorization =
            new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", accessToken);
        var resposta = await client.SendAsync(pedido);

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        using var payload = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        Assert.Equal(email, payload.RootElement.GetProperty("email").GetString());
        Assert.Equal("profissional", payload.RootElement.GetProperty("papel").GetString());
    }

    private async Task<HttpResponseMessage> CadastrarProfissionalAsync(HttpClient client, string email)
    {
        var cardiologiaId = await BuscarSpecialtyIdPorCodeAsync("cardiology");
        var corpo = JsonSerializer.Serialize(new
        {
            nome = "Dra. Ana Souza",
            email,
            senha = "senha-forte-123",
            nomeConselho = "CRM",
            registroConselho = "123456-MS",
            especialidades = new[] { cardiologiaId },
        });
        var resposta = await client.PostAsync(
            CadastroProfissionalPath, new StringContent(corpo, Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.Created, resposta.StatusCode);
        return resposta;
    }

    private static async Task<HttpResponseMessage> EntrarAsync(HttpClient client, string email, string senha)
    {
        var corpo = JsonSerializer.Serialize(new { email, senha });
        return await client.PostAsync(
            SessoesPath, new StringContent(corpo, Encoding.UTF8, "application/json"));
    }

    private static async Task<HttpResponseMessage> RenovarAsync(HttpClient client, string? valorRefresh)
    {
        var pedido = new HttpRequestMessage(HttpMethod.Post, RenovacaoPath);
        pedido.Headers.TryAddWithoutValidation("X-Vivora-CSRF", "confirmado");
        if (valorRefresh is not null)
            pedido.Headers.TryAddWithoutValidation("Cookie", $"vivora_refresh={valorRefresh}");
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

    private static (string? Valor, string? Cabecalho) LerCookieRefresh(HttpResponseMessage resposta)
    {
        if (!resposta.Headers.TryGetValues("Set-Cookie", out var valores))
            return (null, null);

        var cabecalho = valores.FirstOrDefault(v => v.StartsWith("vivora_refresh=", StringComparison.Ordinal));
        if (cabecalho is null)
            return (null, null);

        var primeiraParte = cabecalho.Split(';')[0];
        return (primeiraParte["vivora_refresh=".Length..], cabecalho);
    }

    private static string LerPayload(string accessToken)
    {
        var segmento = accessToken.Split('.')[1];
        var completado = segmento.PadRight(segmento.Length + (4 - segmento.Length % 4) % 4, '=');
        return Encoding.UTF8.GetString(Convert.FromBase64String(completado));
    }

    private static string? LerClaim(string accessToken, string nome)
    {
        using var payload = JsonDocument.Parse(LerPayload(accessToken));
        return payload.RootElement.TryGetProperty(nome, out var valor) ? valor.GetString() : null;
    }
}
