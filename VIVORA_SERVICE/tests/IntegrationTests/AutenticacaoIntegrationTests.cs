using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Vivora.Domain.Identity;
using Vivora.Infrastructure.Identity.Security;

namespace Vivora.IntegrationTests;

/// <summary>
/// AC3 e AC4 (HU-002) atravessando a borda HTTP real e o banco real: POST /api/identidade/sessoes
/// autentica com e-mail + senha. AC3 — credenciais corretas emitem a sessão (access JWT de
/// claims MÍNIMAS exatas {sub, role, jti, exp, iss, aud} — SEG-A03/A04 — e refresh opaco só em
/// cookie HttpOnly/Secure/Strict) e o hash da senha é atualizado no mesmo login quando o custo
/// gravado está abaixo da política (SEG-A02). AC4 — credenciais incorretas devolvem UM erro
/// genérico tipado credenciais-invalidas (422), sem distinguir e-mail existente de inexistente
/// (SEG-A11 — anti enumeração de contas).
/// </summary>
[Collection("vivora-api")]
public sealed class AutenticacaoIntegrationTests
{
    private const string CadastroPath = "/api/identidade/pacientes";
    private const string SessoesPath = "/api/identidade/sessoes";

    private readonly VivoraPostgresFixture _postgres;

    public AutenticacaoIntegrationTests(VivoraPostgresFixture postgres) => _postgres = postgres;

    /// <summary>
    /// AC3 caminho feliz: conta existente entra com e-mail e senha corretos e recebe a sessão —
    /// access JWT no corpo + refresh opaco em cookie HttpOnly/Secure/SameSite=Strict.
    /// </summary>
    [Fact]
    public async Task Deve_EmitirSessao_QuandoCredenciaisForemCorretas()
    {
        var email = $"login-{Guid.NewGuid():N}@exemplo.com";
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();

        var cadastro = await CadastrarAsync(client, "Maria Oliveira", email, "senha-forte-123");
        Assert.Equal(HttpStatusCode.Created, cadastro.StatusCode);

        var resposta = await LogarAsync(client, email, "senha-forte-123");

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        Assert.Equal("application/json", resposta.Content.Headers.ContentType?.MediaType);

        using var payload = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        var raiz = payload.RootElement;
        var accessToken = raiz.GetProperty("accessToken").GetString()!;
        Assert.Equal(3, accessToken.Split('.').Length);
        Assert.Equal("Bearer", raiz.GetProperty("tokenType").GetString());
        Assert.InRange(raiz.GetProperty("expiresIn").GetInt32(), 1, 900); // ≤ 15 min (SEG-A03)

        var usuario = raiz.GetProperty("usuario");
        Assert.Equal(email, usuario.GetProperty("email").GetString());
        Assert.Equal("Maria Oliveira", usuario.GetProperty("nome").GetString());
        Assert.Equal("paciente", usuario.GetProperty("papel").GetString());

        // Refresh opaco só em cookie — nunca no corpo (D11/SEG-A06).
        var (valorRefresh, cabecalhoCookie) = LerCookieRefresh(resposta);
        Assert.NotNull(valorRefresh);
        Assert.DoesNotContain("refresh", raiz.GetRawText(), StringComparison.OrdinalIgnoreCase);
        var atributos = cabecalhoCookie!.Split(';').Skip(1)
            .Select(a => a.Trim())
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        Assert.Contains("HttpOnly", atributos);
        Assert.Contains("Secure", atributos);
        Assert.Contains("SameSite=Strict", atributos);
    }

    /// <summary>
    /// Contrato exato de claims do access JWT (SEG-A03/A04): o payload contém SOMENTE
    /// {sub, role, jti, exp, iss, aud} — nenhuma outra claim, e nunca e-mail ou nome no token.
    /// </summary>
    [Fact]
    public async Task Deve_ConterClaimsMinimasExatas_QuandoEmitirAccessToken()
    {
        var email = $"claims-{Guid.NewGuid():N}@exemplo.com";
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();

        var cadastro = await CadastrarAsync(client, "Maria Oliveira", email, "senha-forte-123");
        using var cadastroPayload = JsonDocument.Parse(await cadastro.Content.ReadAsStringAsync());
        var usuarioId = Guid.Parse(cadastroPayload.RootElement.GetProperty("usuario").GetProperty("id").GetString()!);

        var resposta = await LogarAsync(client, email, "senha-forte-123");
        using var payload = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        var accessToken = payload.RootElement.GetProperty("accessToken").GetString()!;

        using var token = JsonDocument.Parse(DecodificarPayloadJwt(accessToken));
        var nomesDasClaims = token.RootElement.EnumerateObject()
            .Select(c => c.Name)
            .ToHashSet(StringComparer.Ordinal);

        Assert.Equal(
            new HashSet<string>(StringComparer.Ordinal) { "sub", "role", "jti", "exp", "iss", "aud" },
            nomesDasClaims);

        // Valores contratuais: sub = id da conta, role = papel da âncora, iss/aud do contrato.
        Assert.Equal(usuarioId.ToString(), token.RootElement.GetProperty("sub").GetString());
        Assert.Equal("paciente", token.RootElement.GetProperty("role").GetString());
        Assert.Equal("vivora-api", token.RootElement.GetProperty("iss").GetString());
        Assert.Equal("vivora-client", token.RootElement.GetProperty("aud").GetString());
        Assert.True(token.RootElement.GetProperty("exp").GetInt32() > 0);
        Assert.NotEmpty(token.RootElement.GetProperty("jti").GetString()!);

        // SEG-A03: nenhum dado pessoal no payload.
        Assert.DoesNotContain(email, token.RootElement.GetRawText(), StringComparison.Ordinal);
        Assert.DoesNotContain("Maria Oliveira", token.RootElement.GetRawText(), StringComparison.Ordinal);
    }

    /// <summary>
    /// SEG-A02 (teste mandado): hash gravado com custo abaixo da política é refeito no PRÓPRIO
    /// login, na mesma transação que abre a sessão — o hash no banco passa a ter o custo atual
    /// (≥ 11) e continua validando a mesma senha.
    /// </summary>
    [Fact]
    public async Task Deve_Atualizar_Hash_da_Senha_Quando_Custo_For_Menor_Que_A_Politica()
    {
        var email = $"rehash-{Guid.NewGuid():N}@exemplo.com";
        var senha = "senha-forte-123";
        var hasherAntigo = new BcryptPasswordHasher(workFactor: 4); // custo abaixo da política (≥ 11)
        var usuarioId = Guid.CreateVersion7();

        // Conta existente com hash de custo baixo — inserida direto no banco (sem passar pela
        // política atual), como uma conta criada antes de um aumento de custo.
        await using (var contexto = VivoraPostgresFixture.CreateContext(_postgres.ConnectionString))
        {
            contexto.Set<User>().Add(User.Create(
                usuarioId, email, hasherAntigo.Hash(senha), "Maria Oliveira"));
            contexto.Set<Patient>().Add(Patient.Create(usuarioId)); // âncora do papel (M4)
            await contexto.SaveChangesAsync();
        }

        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();

        var resposta = await LogarAsync(client, email, senha);

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);

        await using var verificacao = VivoraPostgresFixture.CreateContext(_postgres.ConnectionString);
        var user = await verificacao.Set<User>().FirstOrDefaultAsync(u => u.Id == usuarioId);
        Assert.NotNull(user);
        Assert.Contains("$11$", user.PasswordHash, StringComparison.Ordinal); // custo atualizado
        Assert.DoesNotContain("$04$", user.PasswordHash, StringComparison.Ordinal);
        Assert.True(new BcryptPasswordHasher(workFactor: 11).Verify(senha, user.PasswordHash));

        // A sessão foi aberta na MESMA transação do upgrade de hash (refresh persistido).
        var tokens = await verificacao.Set<RefreshToken>().Where(t => t.UserId == usuarioId).ToListAsync();
        Assert.Single(tokens);
    }

    /// <summary>
    /// AC4: senha incorreta devolve UM erro genérico tipado credenciais-invalidas (422) — sem
    /// revelar qual campo errou e sem distinguir de e-mail inexistente.
    /// </summary>
    [Fact]
    public async Task Deve_RetornarCredenciaisInvalidas_QuandoSenhaIncorreta()
    {
        var email = $"senha-errada-{Guid.NewGuid():N}@exemplo.com";
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();

        await CadastrarAsync(client, "Maria Oliveira", email, "senha-forte-123");
        var resposta = await LogarAsync(client, email, "senha-errada-999");

        await VerificarCredenciaisInvalidasAsync(resposta);
    }

    /// <summary>
    /// AC4 + SEG-A11: e-mail inexistente devolve EXATAMENTE a mesma resposta de senha errada —
    /// status, código e mensagem idênticos (não enumera contas). O tempo de resposta é equalizado
    /// pela verificação de um hash dummy na ausência da conta (implementação do caso de uso).
    /// </summary>
    [Fact]
    public async Task Deve_NaoDistinguirContaInexistente_QuandoEmailNaoExiste()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();

        var inexistente = await LogarAsync(client, $"ninguem-{Guid.NewGuid():N}@exemplo.com", "senha-forte-123");
        await VerificarCredenciaisInvalidasAsync(inexistente);

        // Mesma resposta de senha errada em conta existente — corpo idêntico (anti enumeração).
        var email = $"compara-{Guid.NewGuid():N}@exemplo.com";
        await CadastrarAsync(client, "Maria Oliveira", email, "senha-forte-123");
        var senhaErrada = await LogarAsync(client, email, "senha-errada-999");

        Assert.Equal(
            await inexistente.Content.ReadAsStringAsync(),
            await senhaErrada.Content.ReadAsStringAsync());
    }

    private static async Task<HttpResponseMessage> CadastrarAsync(
        HttpClient client, string nome, string email, string senha)
    {
        var corpo = JsonSerializer.Serialize(new { nome, email, senha });
        return await client.PostAsync(CadastroPath, new StringContent(corpo, Encoding.UTF8, "application/json"));
    }

    private static async Task<HttpResponseMessage> LogarAsync(HttpClient client, string email, string senha)
    {
        var corpo = JsonSerializer.Serialize(new { email, senha });
        return await client.PostAsync(SessoesPath, new StringContent(corpo, Encoding.UTF8, "application/json"));
    }

    private static async Task VerificarCredenciaisInvalidasAsync(HttpResponseMessage resposta)
    {
        Assert.Equal(HttpStatusCode.UnprocessableEntity, resposta.StatusCode);
        Assert.Equal("application/problem+json", resposta.Content.Headers.ContentType?.MediaType);

        using var payload = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        var raiz = payload.RootElement;
        Assert.Equal(422, raiz.GetProperty("status").GetInt32());
        Assert.Equal("credenciais-invalidas", raiz.GetProperty("type").GetString());

        var erros = raiz.GetProperty("errors").EnumerateArray().ToList();
        var erro = Assert.Single(erros); // UM erro genérico — sem apontar campo
        Assert.Equal("credenciais-invalidas", erro.GetProperty("code").GetString());
        Assert.False(erro.TryGetProperty("field", out _)); // não revela qual campo errou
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

    /// <summary>Decodifica o payload (segmento 2) de um JWT — base64url sem padding.</summary>
    private static string DecodificarPayloadJwt(string token)
    {
        var partes = token.Split('.');
        Assert.Equal(3, partes.Length);
        var payload = partes[1].Replace('-', '+').Replace('_', '/');
        payload = payload.PadRight(payload.Length + (4 - payload.Length % 4) % 4, '=');
        return Encoding.UTF8.GetString(Convert.FromBase64String(payload));
    }
}