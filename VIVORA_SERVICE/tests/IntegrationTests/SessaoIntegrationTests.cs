using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.Tokens;
using Vivora.Domain.Identity;
using Vivora.Application.Identity.UseCases;
using Vivora.Infrastructure.Identity.Security;

namespace Vivora.IntegrationTests;

/// <summary>
/// Ciclo de vida da sessão (D11 / SEG-A05–A10, HU-002) atravessando a borda HTTP real e o
/// banco real: POST /api/identidade/sessoes/renovacao gira o refresh a cada uso (SEG-A06),
/// reuso de token revogado derruba a família inteira com evento de segurança sem o token
/// (SEG-A07), refresh expirado exige novo login (SEG-A08), toda mutação do cookie exige o
/// cabeçalho anti-CSRF (D11/SEG-A17), logout é idempotente e real no servidor mesmo com o
/// access expirado (SEG-A09) e a rota protegida /atual só responde com access JWT válido —
/// assinatura obrigatória, alg:none rejeitado, iss/aud/exp validados (SEG-A04).
/// </summary>
[Collection("vivora-api")]
public sealed class SessaoIntegrationTests
{
    private const string CadastroPath = "/api/identidade/pacientes";
    private const string RenovacaoPath = "/api/identidade/sessoes/renovacao";
    private const string SairPath = "/api/identidade/sessoes/sair";
    private const string AtualPath = "/api/identidade/sessoes/atual";
    private const string CsrfHeaderName = "X-Vivora-CSRF";

    private readonly VivoraPostgresFixture _postgres;

    public SessaoIntegrationTests(VivoraPostgresFixture postgres) => _postgres = postgres;

    /// <summary>
    /// Renovação feliz (SEG-A06): o refresh presented gira — resposta 200 com novo access
    /// JWT e novo refresh em cookie (HttpOnly/Secure/Strict), valor diferente do anterior;
    /// no banco o token antigo está revogado e ligado ao substituto pela cadeia de rotação.
    /// </summary>
    [Fact]
    public async Task Deve_EmitirNovaSessao_Quando_Renovar_Com_Refresh_Valido()
    {
        var email = $"renova-{Guid.NewGuid():N}@exemplo.com";
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();

        var cadastro = await CadastrarAsync(client, "Maria Oliveira", email, "senha-forte-123");
        var (valorAntigo, _) = LerCookieRefresh(cadastro);
        using var cadastroPayload = JsonDocument.Parse(await cadastro.Content.ReadAsStringAsync());
        var usuarioId = Guid.Parse(cadastroPayload.RootElement.GetProperty("usuario").GetProperty("id").GetString()!);

        var resposta = await RenovarAsync(client, valorAntigo);

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        using var payload = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        var raiz = payload.RootElement;
        var accessToken = raiz.GetProperty("accessToken").GetString()!;
        Assert.NotEmpty(accessToken);
        Assert.Equal("Bearer", raiz.GetProperty("tokenType").GetString());
        Assert.InRange(raiz.GetProperty("expiresIn").GetInt32(), 1, 900); // ≤ 15 min (SEG-A03)
        Assert.Equal(email, raiz.GetProperty("usuario").GetProperty("email").GetString());
        Assert.Equal("paciente", raiz.GetProperty("usuario").GetProperty("papel").GetString());

        // O refresh cru nunca vai para o corpo — só em cookie (D11/SEG-A06).
        Assert.DoesNotContain("refresh", raiz.GetRawText(), StringComparison.OrdinalIgnoreCase);
        var (valorNovo, cabecalhoCookie) = LerCookieRefresh(resposta);
        Assert.NotNull(valorNovo);
        Assert.NotEqual(valorAntigo, valorNovo);
        var atributos = cabecalhoCookie!.Split(';').Skip(1)
            .Select(a => a.Trim())
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        Assert.Contains("HttpOnly", atributos);
        Assert.Contains("Secure", atributos);
        Assert.Contains("SameSite=Strict", atributos);

        // Rotação gravada: o apresentado está revogado e substituído; o novo está ativo.
        var gerador = new RefreshTokenGenerator();
        await using var verificacao = VivoraPostgresFixture.CreateContext(_postgres.ConnectionString);
        var tokens = await verificacao.Set<RefreshToken>().Where(t => t.UserId == usuarioId).ToListAsync();
        Assert.Equal(2, tokens.Count);

        var antigo = tokens.Single(t => t.TokenHash == gerador.Hash(valorAntigo!));
        Assert.NotNull(antigo.RevokedAt);
        Assert.NotNull(antigo.ReplacedById);

        var novo = tokens.Single(t => t.TokenHash == gerador.Hash(valorNovo!));
        Assert.Null(novo.RevokedAt);
        Assert.Equal(novo.Id, antigo.ReplacedById); // cadeia: antigo → novo
        Assert.Null(novo.ReplacedById);
        Assert.True(novo.ExpiresAt > DateTimeOffset.UtcNow);
    }

    /// <summary>
    /// SEG-A06 (teste mandado <c>Deve_Invalidar_Refresh_Anterior_Quando_Renovar_Token</c>):
    /// o refresh apresentado é revogado na mesma resposta que emite o novo — reapresentar o
    /// valor anterior é recusado (401), e só o valor mais recente da cadeia renova.
    /// </summary>
    [Fact]
    public async Task Deve_Invalidar_Refresh_Anterior_Quando_Renovar_Token()
    {
        var email = $"rotacao-{Guid.NewGuid():N}@exemplo.com";
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();

        var cadastro = await CadastrarAsync(client, "Maria Oliveira", email, "senha-forte-123");
        var (valorPrimeiro, _) = LerCookieRefresh(cadastro);

        var renovacao = await RenovarAsync(client, valorPrimeiro);
        Assert.Equal(HttpStatusCode.OK, renovacao.StatusCode);
        var (valorSegundo, _) = LerCookieRefresh(renovacao);

        // O valor novo renova normalmente — a cadeia continua.
        var segundaRenovacao = await RenovarAsync(client, valorSegundo);
        Assert.Equal(HttpStatusCode.OK, segundaRenovacao.StatusCode);

        // O valor já consumido é invalidado imediatamente (SEG-A06): reuso é recusado.
        var reapresentacao = await RenovarAsync(client, valorPrimeiro);
        Assert.Equal(HttpStatusCode.Unauthorized, reapresentacao.StatusCode);
        using var problema = JsonDocument.Parse(await reapresentacao.Content.ReadAsStringAsync());
        Assert.Equal("sessao-reutilizada", problema.RootElement.GetProperty("type").GetString());
    }

    /// <summary>
    /// SEG-A07 (teste mandado <c>Deve_Revogar_Toda_Sessao_Quando_Refresh_For_Reutilizado</c>):
    /// refresh revogado reaparecendo é assinatura de token roubado — a família inteira
    /// (todos os refresh da cadeia, inclusive o mais recente) é revogada e o evento de
    /// segurança registra id de sessão + correlation id SEM o token (Premissa VI).
    /// </summary>
    [Fact]
    public async Task Deve_Revogar_Toda_Sessao_Quando_Refresh_For_Reutilizado()
    {
        var email = $"reuso-{Guid.NewGuid():N}@exemplo.com";
        var traceId = Guid.NewGuid().ToString("N"); // 32 hex — trace-id W3C válido
        var captura = new CapturingLoggerProvider();
        using var factory = new VivoraApiFactory(
            _postgres.ConnectionString,
            configureTestServices: services => services.AddSingleton<ILoggerProvider>(captura));
        var client = factory.CreateClient();

        var cadastro = await CadastrarAsync(client, "Maria Oliveira", email, "senha-forte-123");
        using var cadastroPayload = JsonDocument.Parse(await cadastro.Content.ReadAsStringAsync());
        var usuarioId = Guid.Parse(cadastroPayload.RootElement.GetProperty("usuario").GetProperty("id").GetString()!);
        var (valorPrimeiro, _) = LerCookieRefresh(cadastro);

        // Dois giros: T1 → T2 → T3 (família de três elos na cadeia de rotação).
        var renovacao1 = await RenovarAsync(client, valorPrimeiro);
        Assert.Equal(HttpStatusCode.OK, renovacao1.StatusCode);
        var (valorSegundo, _) = LerCookieRefresh(renovacao1);

        var renovacao2 = await RenovarAsync(client, valorSegundo);
        Assert.Equal(HttpStatusCode.OK, renovacao2.StatusCode);
        var (valorTerceiro, _) = LerCookieRefresh(renovacao2);

        // Reapresentação de token já consumido: reuso detectado (SEG-A07). Snapshot prévio
        // isola o evento desta requisição — o request seguinte, com o token da família morta,
        // também registra reuso (comportamento correto: cada reapresentação é um evento).
        var entradasAntesDoReuso = captura.Entries;
        var reuso = await RenovarAsync(
            client,
            valorPrimeiro,
            traceparent: $"00-{traceId}-{Guid.NewGuid().ToString("N")[..16]}-01");
        Assert.Equal(HttpStatusCode.Unauthorized, reuso.StatusCode);
        using var problema = JsonDocument.Parse(await reuso.Content.ReadAsStringAsync());
        Assert.Equal("sessao-reutilizada", problema.RootElement.GetProperty("type").GetString());

        // Família inteira revogada — todos os refresh da sessão, inclusive o mais recente.
        var gerador = new RefreshTokenGenerator();
        await using var verificacao = VivoraPostgresFixture.CreateContext(_postgres.ConnectionString);
        var tokens = await verificacao.Set<RefreshToken>().Where(t => t.UserId == usuarioId).ToListAsync();
        Assert.Equal(3, tokens.Count);
        Assert.All(tokens, t => Assert.NotNull(t.RevokedAt));

        // Evento de segurança (SEG-A07): id de sessão + correlation id, sem o token —
        // avaliado ANTES do request seguinte (cada reapresentação de token morto registra
        // seu próprio evento; o snapshot isola exatamente a requisição de reuso).
        var idPrimeiro = tokens.Single(t => t.TokenHash == gerador.Hash(valorPrimeiro!)).Id;
        var evento = Assert.Single(
            captura.Entries.Skip(entradasAntesDoReuso.Count),
            e => e.Category == typeof(RefreshSession).FullName);
        Assert.True(evento.Level >= LogLevel.Warning);
        Assert.Contains(idPrimeiro.ToString(), evento.Message, StringComparison.Ordinal);
        Assert.Contains(traceId, evento.Message, StringComparison.Ordinal); // correlation do traceparent
        Assert.DoesNotContain(valorPrimeiro!, evento.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(valorSegundo!, evento.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(valorTerceiro!, evento.Message, StringComparison.Ordinal);

        // O token que o legítimo portador tem na mão também parou de renovar (família morta).
        var renovacaoAposReuso = await RenovarAsync(client, valorTerceiro);
        Assert.Equal(HttpStatusCode.Unauthorized, renovacaoAposReuso.StatusCode);
    }

    /// <summary>
    /// D11/SEG-A17 (teste mandado <c>Deve_Negar_Renovacao_Quando_Header_AntiCSRF_Ausente</c>):
    /// toda mutação que depende do cookie de refresh exige o cabeçalho custom — ausência ou
    /// valor em branco é 400 tipado csrf-header-ausente, e a sessão não é consumida.
    /// </summary>
    [Fact]
    public async Task Deve_Negar_Renovacao_Quando_Header_AntiCSRF_Ausente()
    {
        var email = $"csrf-{Guid.NewGuid():N}@exemplo.com";
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();

        var cadastro = await CadastrarAsync(client, "Maria Oliveira", email, "senha-forte-123");
        var (valor, _) = LerCookieRefresh(cadastro);

        // Cabeçalho ausente na renovação.
        var semCabecalho = await RenovarAsync(client, valor, comCabecalhoAntiCsrf: false);
        await VerificarCsrfAusenteAsync(semCabecalho);

        // Cabeçalho em branco é o mesmo que ausente.
        var pedidoVazio = new HttpRequestMessage(HttpMethod.Post, RenovacaoPath);
        pedidoVazio.Headers.TryAddWithoutValidation("Cookie", $"vivora_refresh={valor}");
        pedidoVazio.Headers.Add(CsrfHeaderName, "   ");
        await VerificarCsrfAusenteAsync(await client.SendAsync(pedidoVazio));

        // A revogação também é mutação do cookie — exige o cabeçalho também.
        var sairSemCabecalho = await SairAsync(client, valor, comCabecalhoAntiCsrf: false);
        await VerificarCsrfAusenteAsync(sairSemCabecalho);

        // Nada foi consumido pelas tentativas negadas: com o cabeçalho, renova normal.
        var comCabecalho = await RenovarAsync(client, valor);
        Assert.Equal(HttpStatusCode.OK, comCabecalho.StatusCode);
    }

    /// <summary>
    /// Renovação sem sessão apresentado (cookie ausente) ou com valor desconhecido (hash
    /// inexistente no banco): 401 tipado sessao-invalida — não revela qual dos dois foi.
    /// </summary>
    [Fact]
    public async Task Deve_Negar_Renovacao_Quando_Sessao_Ausente_Ou_Desconhecida()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();

        var semSessao = await RenovarAsync(client, null);
        await VerificarSessaoInvalidaAsync(semSessao);

        var desconhecida = await RenovarAsync(client, new RefreshTokenGenerator().Generate());
        await VerificarSessaoInvalidaAsync(desconhecida);
    }

    /// <summary>
    /// SEG-A08: refresh fora da janela de 30 dias (expirado) exige novo login — a renovação
    /// é recusada com 401 tipado sessao-expirada, mesmo com o token ativo (não revogado).
    /// </summary>
    [Fact]
    public async Task Deve_Negar_Renovacao_Quando_Refresh_Expirado()
    {
        var email = $"expirado-{Guid.NewGuid():N}@exemplo.com";
        var valorExpirado = new RefreshTokenGenerator().Generate();
        var usuarioId = Guid.CreateVersion7();

        // Conta com refresh cuja janela fechou — inserida direto no banco (o fluxo de produto
        // nunca cria token expirado; a expiração é condição de tempo, não de estado).
        await using (var contexto = VivoraPostgresFixture.CreateContext(_postgres.ConnectionString))
        {
            contexto.Set<User>().Add(User.Create(
                usuarioId, email, new BcryptPasswordHasher(workFactor: 11).Hash("senha-forte-123"), "Maria Oliveira"));
            contexto.Set<Patient>().Add(Patient.Create(usuarioId)); // âncora do papel (M4)
            contexto.Set<RefreshToken>().Add(RefreshToken.Create(
                Guid.CreateVersion7(),
                usuarioId,
                new RefreshTokenGenerator().Hash(valorExpirado),
                DateTimeOffset.UtcNow.AddDays(-31),
                DateTimeOffset.UtcNow.AddDays(-1)));
            await contexto.SaveChangesAsync();
        }

        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();

        var resposta = await RenovarAsync(client, valorExpirado);

        Assert.Equal(HttpStatusCode.Unauthorized, resposta.StatusCode);
        using var payload = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        Assert.Equal("sessao-expirada", payload.RootElement.GetProperty("type").GetString());
    }

    /// <summary>
    /// SEG-A09 logout real: 204, refresh revogado no servidor e cookie limpo na resposta —
    /// o valor revogado deixa de renovar. O estado do servidor, não do navegador, decide.
    /// </summary>
    [Fact]
    public async Task Deve_Revogar_Sessao_Quando_Fazer_Logout()
    {
        var email = $"logout-{Guid.NewGuid():N}@exemplo.com";
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();

        var cadastro = await CadastrarAsync(client, "Maria Oliveira", email, "senha-forte-123");
        using var cadastroPayload = JsonDocument.Parse(await cadastro.Content.ReadAsStringAsync());
        var usuarioId = Guid.Parse(cadastroPayload.RootElement.GetProperty("usuario").GetProperty("id").GetString()!);
        var (valor, _) = LerCookieRefresh(cadastro);

        var resposta = await SairAsync(client, valor);

        Assert.Equal(HttpStatusCode.NoContent, resposta.StatusCode);

        // Revogação efetiva no banco.
        await using var verificacao = VivoraPostgresFixture.CreateContext(_postgres.ConnectionString);
        var token = await verificacao.Set<RefreshToken>().SingleAsync(t => t.UserId == usuarioId);
        Assert.NotNull(token.RevokedAt);

        // Cookie limpo (expira no cliente) — o navegador descarta a credencial.
        var (_, cabecalhoCookie) = LerCookieRefresh(resposta);
        Assert.NotNull(cabecalhoCookie);
        var atributos = cabecalhoCookie!.Split(';').Skip(1)
            .Select(a => a.Trim())
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        Assert.True(
            atributos.Contains("max-age=0")
            || atributos.Any(a => a.StartsWith("expires=", StringComparison.OrdinalIgnoreCase)));

        // O refresh revogado não renova mais.
        var renovacao = await RenovarAsync(client, valor);
        Assert.Equal(HttpStatusCode.Unauthorized, renovacao.StatusCode);
    }

    /// <summary>
    /// SEG-A09 idempotência: logout repetido (token já revogado) e logout sem sessão
    /// (cookie ausente) devolvem o mesmo 204 — nenhuma resposta revela estado prévio.
    /// </summary>
    [Fact]
    public async Task Deve_Ser_Idempotente_Quando_Logout_Repetido_Ou_Sem_Sessao()
    {
        var email = $"idempotente-{Guid.NewGuid():N}@exemplo.com";
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();

        var cadastro = await CadastrarAsync(client, "Maria Oliveira", email, "senha-forte-123");
        var (valor, _) = LerCookieRefresh(cadastro);

        var primeiro = await SairAsync(client, valor);
        var segundo = await SairAsync(client, valor); // já revogado — idempotente
        var semSessao = await SairAsync(client, null); // sem cookie — nada a revogar

        Assert.Equal(HttpStatusCode.NoContent, primeiro.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, segundo.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, semSessao.StatusCode);
    }

    /// <summary>
    /// SEG-A09: logout funciona mesmo com o access JWT expirado — a revogação usa o refresh
    /// do cookie, nunca o access. O access expirado aqui é forjado com a chave do host
    /// (assinatura/iss/aud válidos, exp no passado): a rota não depende dele.
    /// </summary>
    [Fact]
    public async Task Deve_Revogar_Sessao_Quando_Logout_Com_Access_Expirado()
    {
        var email = $"access-expirado-{Guid.NewGuid():N}@exemplo.com";
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();

        var cadastro = await CadastrarAsync(client, "Maria Oliveira", email, "senha-forte-123");
        using var cadastroPayload = JsonDocument.Parse(await cadastro.Content.ReadAsStringAsync());
        var usuarioId = Guid.Parse(cadastroPayload.RootElement.GetProperty("usuario").GetProperty("id").GetString()!);
        var (valor, _) = LerCookieRefresh(cadastro);

        var accessExpirado = ForjarAccessToken(
            factory.SigningKeyBase64,
            usuarioId,
            expiracao: DateTimeOffset.UtcNow.AddMinutes(-5));

        var pedido = new HttpRequestMessage(HttpMethod.Post, SairPath);
        pedido.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessExpirado);
        pedido.Headers.TryAddWithoutValidation("Cookie", $"vivora_refresh={valor}");
        pedido.Headers.Add(CsrfHeaderName, "nonce-do-teste");
        var resposta = await client.SendAsync(pedido);

        Assert.Equal(HttpStatusCode.NoContent, resposta.StatusCode);

        await using var verificacao = VivoraPostgresFixture.CreateContext(_postgres.ConnectionString);
        var token = await verificacao.Set<RefreshToken>().SingleAsync(t => t.UserId == usuarioId);
        Assert.NotNull(token.RevokedAt);
    }

    /// <summary>
    /// Rota protegida (SEG-A04): GET /api/identidade/sessoes/atual com access JWT válido
    /// devolve a sessão atual (200 + resumo do usuário); sem Authorization a rota é 401.
    /// </summary>
    [Fact]
    public async Task Deve_RetornarSessaoAtual_Quando_Acessar_Rota_Protegida_Com_Token_Valido()
    {
        var email = $"atual-{Guid.NewGuid():N}@exemplo.com";
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();

        var cadastro = await CadastrarAsync(client, "Maria Oliveira", email, "senha-forte-123");
        using var cadastroPayload = JsonDocument.Parse(await cadastro.Content.ReadAsStringAsync());
        var raiz = cadastroPayload.RootElement;
        var usuarioId = Guid.Parse(raiz.GetProperty("usuario").GetProperty("id").GetString()!);
        var accessToken = raiz.GetProperty("accessToken").GetString()!;

        var resposta = await ObterSessaoAtualAsync(client, accessToken);

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        using var payload = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        var usuario = payload.RootElement;
        Assert.Equal(usuarioId.ToString(), usuario.GetProperty("id").GetString());
        Assert.Equal("Maria Oliveira", usuario.GetProperty("nome").GetString());
        Assert.Equal(email, usuario.GetProperty("email").GetString());
        Assert.Equal("paciente", usuario.GetProperty("papel").GetString());

        // Sem token a rota protegida devolve 401 (SEG-A04).
        var semToken = await client.GetAsync(AtualPath);
        Assert.Equal(HttpStatusCode.Unauthorized, semToken.StatusCode);
    }

    /// <summary>
    /// SEG-A04 validação rígida do JWT: assinar com chave estranha, alg:none, iss errado,
    /// aud errado ou exp no passado — tudo 401. Assinatura válida para conta inexistente
    /// cai no 401 tipado sessao-invalida do caso de uso (não revela que a conta não existe).
    /// </summary>
    [Fact]
    public async Task Deve_Negar_Acesso_Quando_Token_Ausente_Ou_Forgiado()
    {
        var email = $"protegida-{Guid.NewGuid():N}@exemplo.com";
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();

        var cadastro = await CadastrarAsync(client, "Maria Oliveira", email, "senha-forte-123");
        using var cadastroPayload = JsonDocument.Parse(await cadastro.Content.ReadAsStringAsync());
        var raiz = cadastroPayload.RootElement;
        var usuarioId = Guid.Parse(raiz.GetProperty("usuario").GetProperty("id").GetString()!);

        // alg:none — payload bem formado, sem assinatura: rejeitado pela allowlist de algoritmos.
        var semAssinatura = await ObterSessaoAtualAsync(client, ForjarTokenSemAssinatura(usuarioId));
        Assert.Equal(HttpStatusCode.Unauthorized, semAssinatura.StatusCode);

        // iss/aud fora do contrato — 401.
        var issErrado = await ObterSessaoAtualAsync(
            client, ForjarAccessToken(factory.SigningKeyBase64, usuarioId, issuer: "vivora-evil"));
        Assert.Equal(HttpStatusCode.Unauthorized, issErrado.StatusCode);

        var audErrado = await ObterSessaoAtualAsync(
            client, ForjarAccessToken(factory.SigningKeyBase64, usuarioId, audience: "vivora-evil"));
        Assert.Equal(HttpStatusCode.Unauthorized, audErrado.StatusCode);

        // Assinatura de outra chave (256 bits aleatórios) — 401.
        var chaveEstranha = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
        var assinadoComOutraChave = await ObterSessaoAtualAsync(client, ForjarAccessToken(chaveEstranha, usuarioId));
        Assert.Equal(HttpStatusCode.Unauthorized, assinadoComOutraChave.StatusCode);

        // exp no passado — 401.
        var expirado = await ObterSessaoAtualAsync(
            client, ForjarAccessToken(factory.SigningKeyBase64, usuarioId, expiracao: DateTimeOffset.UtcNow.AddMinutes(-5)));
        Assert.Equal(HttpStatusCode.Unauthorized, expirado.StatusCode);

        // Assinatura válida, conta inexistente: 401 tipado sessao-invalida (sem enumeração).
        var contaInexistente = await ObterSessaoAtualAsync(
            client, ForjarAccessToken(factory.SigningKeyBase64, Guid.CreateVersion7()));
        Assert.Equal(HttpStatusCode.Unauthorized, contaInexistente.StatusCode);
        Assert.Equal("application/problem+json", contaInexistente.Content.Headers.ContentType?.MediaType);
        using var problema = JsonDocument.Parse(await contaInexistente.Content.ReadAsStringAsync());
        Assert.Equal("sessao-invalida", problema.RootElement.GetProperty("type").GetString());
    }

    /// <summary>
    /// Invariante de dados (M4): conta sem tabela-âncora de papel é estado impossível pelo
    /// fluxo de produto — a renovação falha com 500 genérico, sem pilha nem tipo de exceção
    /// (ADR-0008 regra 7), em vez de declarar papel inexistente.
    /// </summary>
    [Fact]
    public async Task Deve_RetornarFalhaGenerica_Quando_Tabela_Ancora_For_Removida()
    {
        var email = $"sem-ancora-{Guid.NewGuid():N}@exemplo.com";
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();

        var cadastro = await CadastrarAsync(client, "Maria Oliveira", email, "senha-forte-123");
        using var cadastroPayload = JsonDocument.Parse(await cadastro.Content.ReadAsStringAsync());
        var usuarioId = Guid.Parse(cadastroPayload.RootElement.GetProperty("usuario").GetProperty("id").GetString()!);
        var (valor, _) = LerCookieRefresh(cadastro);

        // Remove a âncora do papel direto no banco — estado que nenhum fluxo de produto cria.
        await using (var contexto = VivoraPostgresFixture.CreateContext(_postgres.ConnectionString))
        {
            var paciente = await contexto.Set<Patient>().FirstOrDefaultAsync(p => p.Id == usuarioId);
            contexto.Set<Patient>().Remove(paciente!);
            await contexto.SaveChangesAsync();
        }

        var resposta = await RenovarAsync(client, valor);

        Assert.Equal(HttpStatusCode.InternalServerError, resposta.StatusCode);
        Assert.Equal("application/problem+json", resposta.Content.Headers.ContentType?.MediaType);
        var corpo = await resposta.Content.ReadAsStringAsync();
        Assert.DoesNotContain("Exception", corpo, StringComparison.Ordinal);
        Assert.DoesNotContain("at Vivora", corpo, StringComparison.Ordinal);
        Assert.DoesNotContain("InvariantViolation", corpo, StringComparison.Ordinal);
    }

    private static async Task<HttpResponseMessage> CadastrarAsync(
        HttpClient client, string nome, string email, string senha)
    {
        var corpo = JsonSerializer.Serialize(new { nome, email, senha });
        return await client.PostAsync(CadastroPath, new StringContent(corpo, Encoding.UTF8, "application/json"));
    }

    /// <summary>POST /renovacao — cookie de refresh + cabeçalho anti-CSRF (+ traceparent opcional).</summary>
    private static async Task<HttpResponseMessage> RenovarAsync(
        HttpClient client,
        string? valorRefresh,
        bool comCabecalhoAntiCsrf = true,
        string? traceparent = null)
    {
        var pedido = new HttpRequestMessage(HttpMethod.Post, RenovacaoPath);
        if (valorRefresh is not null)
            pedido.Headers.TryAddWithoutValidation("Cookie", $"vivora_refresh={valorRefresh}");
        if (comCabecalhoAntiCsrf)
            pedido.Headers.Add(CsrfHeaderName, "nonce-do-teste");
        if (traceparent is not null)
            pedido.Headers.Add("traceparent", traceparent);
        return await client.SendAsync(pedido);
    }

    /// <summary>POST /sair — logout com cookie de refresh + cabeçalho anti-CSRF.</summary>
    private static async Task<HttpResponseMessage> SairAsync(
        HttpClient client, string? valorRefresh, bool comCabecalhoAntiCsrf = true)
    {
        var pedido = new HttpRequestMessage(HttpMethod.Post, SairPath);
        if (valorRefresh is not null)
            pedido.Headers.TryAddWithoutValidation("Cookie", $"vivora_refresh={valorRefresh}");
        if (comCabecalhoAntiCsrf)
            pedido.Headers.Add(CsrfHeaderName, "nonce-do-teste");
        return await client.SendAsync(pedido);
    }

    /// <summary>GET /atual — rota protegida com Bearer opcional (sem token espera 401).</summary>
    private static async Task<HttpResponseMessage> ObterSessaoAtualAsync(HttpClient client, string? accessToken)
    {
        var pedido = new HttpRequestMessage(HttpMethod.Get, AtualPath);
        if (accessToken is not null)
            pedido.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        return await client.SendAsync(pedido);
    }

    private static async Task VerificarCsrfAusenteAsync(HttpResponseMessage resposta)
    {
        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
        Assert.Equal("application/problem+json", resposta.Content.Headers.ContentType?.MediaType);

        using var payload = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        var raiz = payload.RootElement;
        Assert.Equal(400, raiz.GetProperty("status").GetInt32());
        Assert.Equal("csrf-header-ausente", raiz.GetProperty("type").GetString());

        var erro = Assert.Single(raiz.GetProperty("errors").EnumerateArray());
        Assert.Equal("csrf-header-ausente", erro.GetProperty("code").GetString());
    }

    private static async Task VerificarSessaoInvalidaAsync(HttpResponseMessage resposta)
    {
        Assert.Equal(HttpStatusCode.Unauthorized, resposta.StatusCode);
        Assert.Equal("application/problem+json", resposta.Content.Headers.ContentType?.MediaType);

        using var payload = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        Assert.Equal("sessao-invalida", payload.RootElement.GetProperty("type").GetString());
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

    /// <summary>
    /// Forja um access JWT assinado com a chave indicada (SEG-A04: testes de iss/aud/exp e
    /// de chave estranha usam a mesma construção do emissor, com os parâmetros fora do contrato).
    /// </summary>
    private static string ForjarAccessToken(
        string chaveBase64,
        Guid usuarioId,
        string issuer = "vivora-api",
        string audience = "vivora-client",
        DateTimeOffset? expiracao = null)
    {
        var credenciais = new SigningCredentials(
            new SymmetricSecurityKey(Convert.FromBase64String(chaveBase64)),
            SecurityAlgorithms.HmacSha256);

        var token = new JwtSecurityToken(
            issuer: issuer,
            audience: audience,
            claims:
            [
                new(JwtRegisteredClaimNames.Sub, usuarioId.ToString()),
                new("role", "paciente"),
                new(JwtRegisteredClaimNames.Jti, Guid.CreateVersion7().ToString()),
            ],
            notBefore: null,
            expires: (expiracao ?? DateTimeOffset.UtcNow.AddMinutes(10)).UtcDateTime,
            signingCredentials: credenciais);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    /// <summary>Forja a sonda clássica alg:none — segmentos bem formados, assinatura vazia.</summary>
    private static string ForjarTokenSemAssinatura(Guid usuarioId)
    {
        static string Base64Url(byte[] conteudo) =>
            Convert.ToBase64String(conteudo).TrimEnd('=').Replace('+', '-').Replace('/', '_');

        var cabecalho = Base64Url("""{"alg":"none","typ":"JWT"}"""u8.ToArray());
        var payload = Base64Url(JsonSerializer.SerializeToUtf8Bytes(new Dictionary<string, object>
        {
            ["sub"] = usuarioId.ToString(),
            ["role"] = "paciente",
            ["exp"] = DateTimeOffset.UtcNow.AddMinutes(10).ToUnixTimeSeconds(),
            ["iss"] = "vivora-api",
            ["aud"] = "vivora-client",
        }));

        return $"{cabecalho}.{payload}.";
    }
}
