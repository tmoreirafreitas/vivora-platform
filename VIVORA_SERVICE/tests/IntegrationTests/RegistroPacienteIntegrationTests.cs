using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Vivora.Domain.Identity;

namespace Vivora.IntegrationTests;

/// <summary>
/// AC1 e AC2 (HU-002) atravessando a borda HTTP real (WebApplicationFactory) e o banco real
/// (Testcontainers): POST /api/identidade/pacientes cria user (papel paciente) + patient,
/// guarda o hash BCrypt (nunca a senha), normaliza o e-mail (trim + minúsculas), emite a
/// sessão imediata (access JWT no corpo + refresh opaco só em cookie HttpOnly/Secure/
/// SameSite=Strict) e valida a entrada na borda. O token de atualização cru nunca vai para o
/// banco (SEG-A05) nem para o corpo da resposta — apenas o hash é persistido.
/// AC2: e-mail duplicado devolve 409 tipado email-duplicado (campo email) — tanto no caminho
/// comum (verificação antecipada) quanto na corrida entre cadastros simultâneos (constraint
/// ux_users_email mapeada pelo unit of work), sempre com rollback — nada é gravado do perdedor.
/// </summary>
[Collection("vivora-api")]
public sealed class RegistroPacienteIntegrationTests
{
    private const string CadastroPath = "/api/identidade/pacientes";

    private readonly VivoraPostgresFixture _postgres;

    public RegistroPacienteIntegrationTests(VivoraPostgresFixture postgres) => _postgres = postgres;

    [Fact]
    public async Task Deve_CriarPacienteESessao_QuandoPedidoDeCadastroForValido()
    {
        var email = $"maria-{Guid.NewGuid():N}@exemplo.com";
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();

        var resposta = await CadastrarAsync(client, "Maria Oliveira", email, "senha-forte-123");

        Assert.Equal(HttpStatusCode.Created, resposta.StatusCode);

        // Corpo da sessão: access JWT (três segmentos), tipo Bearer, expiração e usuário.
        using var payload = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        var raiz = payload.RootElement;
        var accessToken = raiz.GetProperty("accessToken").GetString()!;
        Assert.Equal(3, accessToken.Split('.').Length);
        Assert.Equal("Bearer", raiz.GetProperty("tokenType").GetString());
        var expiresIn = raiz.GetProperty("expiresIn").GetInt32();
        Assert.InRange(expiresIn, 1, 900); // ≤ 15 minutos (SEG-A03)

        var usuario = raiz.GetProperty("usuario");
        var usuarioId = Guid.Parse(usuario.GetProperty("id").GetString()!);
        Assert.Equal("Maria Oliveira", usuario.GetProperty("nome").GetString());
        Assert.Equal(email, usuario.GetProperty("email").GetString());
        Assert.Equal("paciente", usuario.GetProperty("papel").GetString());

        // Cookie de refresh: opaco, HttpOnly + Secure + SameSite=Strict, Path restrito.
        var (valorRefresh, cabecalhoCookie) = LerCookieRefresh(resposta);
        Assert.NotNull(valorRefresh);
        Assert.NotNull(cabecalhoCookie);
        var atributos = cabecalhoCookie!.Split(';').Skip(1)
            .Select(a => a.Trim())
            .ToHashSet(StringComparer.OrdinalIgnoreCase); // atributos de cookie são case-insensitive (RFC 6265)
        Assert.Contains("HttpOnly", atributos);
        Assert.Contains("Secure", atributos);
        Assert.Contains("SameSite=Strict", atributos);
        Assert.Contains("Path=/api/identidade/sessoes", atributos);

        // Banco: user + patient criados; senha nunca em claro; só o hash do refresh é gravado.
        await using var contexto = VivoraPostgresFixture.CreateContext(_postgres.ConnectionString);
        var user = await contexto.Set<User>().FirstOrDefaultAsync(u => u.Id == usuarioId);
        Assert.NotNull(user);
        Assert.Equal(email, user.Email);
        Assert.Equal("Maria Oliveira", user.FullName);
        Assert.StartsWith("$2", user.PasswordHash);
        Assert.Contains("$11$", user.PasswordHash);
        Assert.True(user.PasswordHash.Length >= 60);
        Assert.DoesNotContain("senha-forte-123", user.PasswordHash, StringComparison.Ordinal);

        var paciente = await contexto.Set<Patient>().FirstOrDefaultAsync(p => p.Id == usuarioId);
        Assert.NotNull(paciente);

        var tokens = await contexto.Set<RefreshToken>().Where(t => t.UserId == usuarioId).ToListAsync();
        var token = Assert.Single(tokens);
        Assert.NotEqual(valorRefresh, token.TokenHash);          // SEG-A05: valor cru nunca gravado
        Assert.DoesNotContain(valorRefresh!, token.TokenHash, StringComparison.Ordinal);
        Assert.Matches("^[0-9a-f]{64}$", token.TokenHash);       // hash SHA-256 em hex
        Assert.Null(token.RevokedAt);
    }

    [Fact]
    public async Task Deve_NormalizarEmail_QuandoEmailTiverEspacosECaixaAlta()
    {
        var emailEntrada = "  Maria@Exemplo.COM  ";
        var emailEsperado = "maria@exemplo.com";
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();

        var resposta = await CadastrarAsync(client, "Maria Oliveira", emailEntrada, "senha-forte-123");

        Assert.Equal(HttpStatusCode.Created, resposta.StatusCode);
        using var payload = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        Assert.Equal(emailEsperado, payload.RootElement.GetProperty("usuario").GetProperty("email").GetString());

        await using var contexto = VivoraPostgresFixture.CreateContext(_postgres.ConnectionString);
        var user = await contexto.Set<User>().FirstOrDefaultAsync(u => u.Email == emailEsperado);
        Assert.NotNull(user);
    }

    [Fact]
    public async Task Deve_RejeitarCadastro_QuandoNomeForVazioOuApenasEspacos()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();

        var vazia = await CadastrarAsync(client, "", $"vazio-{Guid.NewGuid():N}@exemplo.com", "senha-forte-123");
        await VerificarErroDeCampoAsync(vazia, "Nome");

        var espacos = await CadastrarAsync(client, "   ", $"espacos-{Guid.NewGuid():N}@exemplo.com", "senha-forte-123");
        await VerificarErroDeCampoAsync(espacos, "Nome");
    }

    [Fact]
    public async Task Deve_RejeitarCadastro_QuandoEmailForMalFormado()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();

        var resposta = await CadastrarAsync(client, "Maria", "sem-arroba", "senha-forte-123");

        await VerificarErroDeCampoAsync(resposta, "Email");
    }

    [Fact]
    public async Task Deve_RejeitarCadastro_QuandoSenhaEstiverForaDaPolitica()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();

        var curta = await CadastrarAsync(
            client, "Maria", $"curta-{Guid.NewGuid():N}@exemplo.com", "senha1234"); // 9 caracteres
        await VerificarErroDeCampoAsync(curta, "Senha");

        var longa = await CadastrarAsync(
            client, "Maria", $"longa-{Guid.NewGuid():N}@exemplo.com", new string('a', 129));
        await VerificarErroDeCampoAsync(longa, "Senha");
    }

    /// <summary>
    /// AC2 caminho comum: o segundo cadastro com um e-mail já em uso (mesmo com caixa alta e
    /// espaços — a normalização acontece antes da verificação) devolve 409 tipado
    /// email-duplicado apontando o campo email, e nada é gravado da segunda tentativa.
    /// </summary>
    [Fact]
    public async Task Deve_RetornarEmailDuplicado_QuandoEmailJaCadastrado()
    {
        var emailNormalizado = $"maria.dup-{Guid.NewGuid():N}@exemplo.com";
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();

        var primeiro = await CadastrarAsync(client, "Maria Oliveira", emailNormalizado, "senha-forte-123");
        Assert.Equal(HttpStatusCode.Created, primeiro.StatusCode);

        // Mesmo e-mail com variação de caixa e espaços — normaliza para o mesmo valor.
        var segundo = await CadastrarAsync(
            client, "Outra Pessoa", $"  {emailNormalizado.ToUpperInvariant()}  ", "senha-forte-456");

        await VerificarEmailDuplicadoAsync(segundo);

        // Rollback do caminho comum: um único user/patient/refresh para o e-mail.
        await using var contexto = VivoraPostgresFixture.CreateContext(_postgres.ConnectionString);
        var usuarios = await contexto.Set<User>().Where(u => u.Email == emailNormalizado).ToListAsync();
        var usuario = Assert.Single(usuarios);
        Assert.Equal("Maria Oliveira", usuario.FullName);

        var pacientes = await contexto.Set<Patient>().Where(p => p.Id == usuario.Id).ToListAsync();
        Assert.Single(pacientes);

        var tokens = await contexto.Set<RefreshToken>().Where(t => t.UserId == usuario.Id).ToListAsync();
        Assert.Single(tokens);
    }

    /// <summary>
    /// AC2 corrida: dois cadastros simultâneos com o mesmo e-mail — exatamente um vence
    /// (201) e o outro devolve o MESMO erro tipado email-duplicado 409 (a constraint
    /// ux_users_email fecha a janela que a verificação antecipada não cobre). O perdedor não
    /// deixa resíduo: um único user, um único patient e um único refresh token no banco.
    /// </summary>
    [Fact]
    public async Task Deve_RetornarEmailDuplicado_QuandoCadastrosSimultaneos_DisputaremOMesmoEmail()
    {
        var email = $"corrida-{Guid.NewGuid():N}@exemplo.com";
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        using var clientA = factory.CreateClient();
        using var clientB = factory.CreateClient();

        var respostas = await Task.WhenAll(
            CadastrarAsync(clientA, "Maria A", email, "senha-forte-123"),
            CadastrarAsync(clientB, "Maria B", email, "senha-forte-456"));

        Assert.Equal(1, respostas.Count(r => r.StatusCode == HttpStatusCode.Created));
        var conflito = Assert.Single(respostas, r => r.StatusCode == HttpStatusCode.Conflict);
        await VerificarEmailDuplicadoAsync(conflito);

        // Rollback da corrida: o perdedor não gravou user/patient/refresh residual.
        await using var contexto = VivoraPostgresFixture.CreateContext(_postgres.ConnectionString);
        var usuarios = await contexto.Set<User>().Where(u => u.Email == email).ToListAsync();
        var usuario = Assert.Single(usuarios);

        var pacientes = await contexto.Set<Patient>().Where(p => p.Id == usuario.Id).ToListAsync();
        Assert.Single(pacientes);

        var tokens = await contexto.Set<RefreshToken>().Where(t => t.UserId == usuario.Id).ToListAsync();
        Assert.Single(tokens);
    }

    private static async Task VerificarEmailDuplicadoAsync(HttpResponseMessage resposta)
    {
        Assert.Equal("application/problem+json", resposta.Content.Headers.ContentType?.MediaType);

        using var payload = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        var raiz = payload.RootElement;
        Assert.Equal(409, raiz.GetProperty("status").GetInt32());
        Assert.Equal("email-duplicado", raiz.GetProperty("type").GetString());

        var erros = raiz.GetProperty("errors").EnumerateArray().ToList();
        var erro = Assert.Single(erros);
        Assert.Equal("email-duplicado", erro.GetProperty("code").GetString());
        Assert.Equal("email", erro.GetProperty("field").GetString());
    }

    private static async Task<HttpResponseMessage> CadastrarAsync(
        HttpClient client, string nome, string email, string senha)
    {
        var corpo = JsonSerializer.Serialize(new { nome, email, senha });
        return await client.PostAsync(CadastroPath, new StringContent(corpo, Encoding.UTF8, "application/json"));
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

    private static async Task VerificarErroDeCampoAsync(HttpResponseMessage resposta, string campo)
    {
        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
        Assert.Equal("application/problem+json", resposta.Content.Headers.ContentType?.MediaType);

        using var payload = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        var raiz = payload.RootElement;
        Assert.Equal(400, raiz.GetProperty("status").GetInt32());

        var erros = raiz.GetProperty("errors").EnumerateArray().ToList();
        Assert.Contains(erros, erro => erro.GetProperty("field").GetString() == campo);
        Assert.All(erros, erro => Assert.Equal("validacao-de-campo", erro.GetProperty("code").GetString()));
    }
}
