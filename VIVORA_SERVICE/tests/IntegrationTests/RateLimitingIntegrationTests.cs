using System.Net;
using System.Text;
using System.Text.Json;

namespace Vivora.IntegrationTests;

/// <summary>
/// Rate limiting de autenticação (SEG-A12, HU-002): parâmetros aprovados no kickoff —
/// 5 falhas/conta em 15min e 20 tentativas/IP por hora nos endpoints de cadastro/login/
/// recuperação/redefinição — com 429 + Retry-After. O bloqueio por conta só conta FALHAS
/// (5 logins errados fecham a conta; tentativas certas não a fecham) e não atravessa
/// contas (o partition é a conta normalizada).
/// </summary>
[Collection("vivora-api")]
public sealed class RateLimitingIntegrationTests
{
    private const string CadastroPath = "/api/identidade/pacientes";
    private const string SessoesPath = "/api/identidade/sessoes";

    private readonly VivoraPostgresFixture _postgres;

    public RateLimitingIntegrationTests(VivoraPostgresFixture postgres) => _postgres = postgres;

    /// <summary>
    /// 5 falhas/conta/15min: a sexta tentativa — mesmo com credenciais CORRETAS — é 429 com
    /// Retry-After; outra conta continua entrando (partition por conta, não global).
    /// </summary>
    [Fact]
    public async Task Deve_Bloquear_Login_Quando_Conta_Exceder_Cinco_Falhas_Em_Quinze_Minutos()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();

        var emailAlvo = $"rl-conta-{Guid.NewGuid():N}@exemplo.com";
        await CadastrarAsync(client, "Alvo Limitado", emailAlvo, "senha-forte-123");

        for (var tentativa = 1; tentativa <= 5; tentativa++)
        {
            var falha = await LoginAsync(client, emailAlvo, "senha-errada-999");
            Assert.Equal(HttpStatusCode.UnprocessableContent, falha.StatusCode);
        }

        var bloqueada = await LoginAsync(client, emailAlvo, "senha-forte-123");
        Assert.Equal(HttpStatusCode.TooManyRequests, bloqueada.StatusCode);
        AssertRetryAfter(bloqueada);

        // O bloqueio é da conta-partição: outra conta segue normal.
        var emailOutra = $"rl-outra-{Guid.NewGuid():N}@exemplo.com";
        await CadastrarAsync(client, "Outra Conta", emailOutra, "senha-forte-456");
        var outraConta = await LoginAsync(client, emailOutra, "senha-forte-456");
        Assert.Equal(HttpStatusCode.OK, outraConta.StatusCode);
    }

    /// <summary>
    /// 20 tentativas/IP/hora nos endpoints de autenticação: a 21ª é 429 com Retry-After —
    /// e e-mails distintos não escapam do partition por IP.
    /// </summary>
    [Fact]
    public async Task Deve_Bloquear_Por_IP_Quando_Exceder_Vinte_Tentativas_De_Autenticacao_Em_Uma_Hora()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();

        for (var tentativa = 1; tentativa <= 20; tentativa++)
        {
            var resposta = await LoginAsync(client, $"rl-ip-{Guid.NewGuid():N}@exemplo.com", "senha-errada-999");
            Assert.Equal(HttpStatusCode.UnprocessableContent, resposta.StatusCode);
        }

        var vigesimaPrimeira = await LoginAsync(client, $"rl-ip-{Guid.NewGuid():N}@exemplo.com", "senha-errada-999");
        Assert.Equal(HttpStatusCode.TooManyRequests, vigesimaPrimeira.StatusCode);
        AssertRetryAfter(vigesimaPrimeira);
    }

    private static void AssertRetryAfter(HttpResponseMessage resposta)
    {
        var valores = resposta.Headers.GetValues("Retry-After").ToList();
        var retryAfter = Assert.Single(valores);
        Assert.True(int.Parse(retryAfter) >= 1, $"Retry-After deve ser ≥ 1 segundo, veio {retryAfter}.");
    }

    private static async Task<HttpResponseMessage> CadastrarAsync(
        HttpClient client, string nome, string email, string senha)
    {
        var corpo = JsonSerializer.Serialize(new { nome, email, senha });
        return await client.PostAsync(CadastroPath, new StringContent(corpo, Encoding.UTF8, "application/json"));
    }

    private static async Task<HttpResponseMessage> LoginAsync(HttpClient client, string email, string senha)
    {
        var corpo = JsonSerializer.Serialize(new { email, senha });
        return await client.PostAsync(SessoesPath, new StringContent(corpo, Encoding.UTF8, "application/json"));
    }
}
