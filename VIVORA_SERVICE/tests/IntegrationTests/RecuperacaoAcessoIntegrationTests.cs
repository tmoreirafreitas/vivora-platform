using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Vivora.Domain.Identity;
using Vivora.Domain.Notifications;
using Vivora.Infrastructure.Identity.Security;

namespace Vivora.IntegrationTests;

/// <summary>
/// Recuperação de acesso (HU-002 AC5 / SEG-A10-A11-A13-A14) atravessando a borda HTTP e o
/// banco real: a solicitação é genérica sem enumerar contas (SEG-A11); o token é opaco, só o
/// hash persiste com janela ≤ 30min e uso único (SEG-A13); nova solicitação revoga a anterior;
/// redefinição recusa a senha atual (SEG-A14) sem consumir o token e, ao concluir, revoga
/// todas as sessões da conta (SEG-A10). O e-mail do link é a Fase 4 — aqui o estado do banco
/// prova a emissão.
/// </summary>
[Collection("vivora-api")]
public sealed class RecuperacaoAcessoIntegrationTests
{
    private const string CadastroPath = "/api/identidade/pacientes";
    private const string SessoesPath = "/api/identidade/sessoes";
    private const string RecuperacaoPath = "/api/identidade/recuperacao";
    private const string RedefinicaoPath = "/api/identidade/recuperacao/redefinicao";

    private readonly VivoraPostgresFixture _postgres;

    public RecuperacaoAcessoIntegrationTests(VivoraPostgresFixture postgres) => _postgres = postgres;

    /// <summary>
    /// AC5 (emissão): solicitação com e-mail registrado cria token aberto com janela ≤ 30min
    /// e só o hash no banco (SEG-A13); o corpo 202 é genérico — nunca traz o token. O e-mail
    /// é normalizado (trim + minúsculas) antes da busca.
    /// </summary>
    [Fact]
    public async Task Deve_CriarTokenDeRecuperacao_Quando_Solicitar_Com_EmailRegistrado()
    {
        var email = $"recup-{Guid.NewGuid():N}@exemplo.com";
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();

        var cadastro = await CadastrarAsync(client, "Maria Oliveira", email, "senha-forte-123");
        using var cadastroPayload = JsonDocument.Parse(await cadastro.Content.ReadAsStringAsync());
        var usuarioId = Guid.Parse(cadastroPayload.RootElement.GetProperty("usuario").GetProperty("id").GetString()!);

        var resposta = await SolicitarRecuperacaoAsync(client, $"  {email.ToUpperInvariant()}  ");

        Assert.Equal(HttpStatusCode.Accepted, resposta.StatusCode);
        Assert.Equal(string.Empty, await resposta.Content.ReadAsStringAsync());

        await using var contexto = VivoraPostgresFixture.CreateContext(_postgres.ConnectionString);
        var token = Assert.Single(await contexto.Set<PasswordResetToken>().Where(t => t.UserId == usuarioId).ToListAsync());
        Assert.Null(token.UsedAt);
        Assert.Matches("^[0-9a-f]{64}$", token.TokenHash); // SHA-256 hex — só o hash persiste
        var agora = DateTimeOffset.UtcNow;
        Assert.True(token.ExpiresAt > agora);
        Assert.True(token.CreatedAt <= agora);
        Assert.True(token.ExpiresAt - token.CreatedAt <= TimeSpan.FromMinutes(30)); // SEG-A13
    }

    /// <summary>
    /// SEG-A11: e-mail inexistente recebe a MESMA resposta (202 genérico, corpo idêntico) —
    /// a API não revela se a conta existe; nenhum token é criado para conta alguma.
    /// </summary>
    [Fact]
    public async Task Deve_DevolverMesmaResposta_Quando_Solicitar_Com_EmailNaoRegistrado()
    {
        var emailReal = $"recup-real-{Guid.NewGuid():N}@exemplo.com";
        var emailFicticio = $"recup-ficticio-{Guid.NewGuid():N}@exemplo.com";
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();

        await CadastrarAsync(client, "Maria Oliveira", emailReal, "senha-forte-123");
        var respostaRegistrado = await SolicitarRecuperacaoAsync(client, emailReal);
        await using var contexto = VivoraPostgresFixture.CreateContext(_postgres.ConnectionString);
        var tokensAntes = await contexto.Set<PasswordResetToken>().CountAsync();

        var respostaFicticio = await SolicitarRecuperacaoAsync(client, emailFicticio);

        Assert.Equal(HttpStatusCode.Accepted, respostaFicticio.StatusCode);
        Assert.Equal(
            await respostaRegistrado.Content.ReadAsStringAsync(),
            await respostaFicticio.Content.ReadAsStringAsync());

        var tokensDepois = await contexto.Set<PasswordResetToken>().CountAsync();
        Assert.Equal(tokensAntes, tokensDepois); // nenhuma emissão para conta inexistente
    }

    /// <summary>
    /// AC5 (freshness): nova solicitação revoga a anterior — só um token aberto por conta;
    /// o elo antigo fica com UsedAt marcado (trilha preservada).
    /// </summary>
    [Fact]
    public async Task Deve_Revogar_TokenAnterior_Quando_Solicitar_Recuperacao_Novamente()
    {
        var email = $"recup-dup-{Guid.NewGuid():N}@exemplo.com";
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();

        var cadastro = await CadastrarAsync(client, "Maria Oliveira", email, "senha-forte-123");
        using var cadastroPayload = JsonDocument.Parse(await cadastro.Content.ReadAsStringAsync());
        var usuarioId = Guid.Parse(cadastroPayload.RootElement.GetProperty("usuario").GetProperty("id").GetString()!);

        await SolicitarRecuperacaoAsync(client, email);
        await SolicitarRecuperacaoAsync(client, email);

        await using var contexto = VivoraPostgresFixture.CreateContext(_postgres.ConnectionString);
        var tokens = await contexto.Set<PasswordResetToken>().Where(t => t.UserId == usuarioId).ToListAsync();
        Assert.Equal(2, tokens.Count);
        Assert.Single(tokens, t => t.UsedAt is null);
        Assert.Contains(tokens, t => t.UsedAt is not null);
    }

    /// <summary>
    /// ADR-0009 item 1/6 (Fase 4): a solicitação registrada grava a notificação de e-mail na
    /// MESMA transação do token (outbox sem broker) — evento `password_recovery`, canal
    /// `email`, estado `pending`, vencimento imediato. SEG-L07/SEG-T03: o conteúdo salvo na
    /// notificação nunca contém token, hash ou link — o link é composto só no envio.
    /// </summary>
    [Fact]
    public async Task Deve_CriarNotificacaoPendente_Quando_SolicitarRecuperacao_Com_EmailRegistrado()
    {
        var email = $"recup-notif-{Guid.NewGuid():N}@exemplo.com";
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();

        var cadastro = await CadastrarAsync(client, "Maria Oliveira", email, "senha-forte-123");
        using var cadastroPayload = JsonDocument.Parse(await cadastro.Content.ReadAsStringAsync());
        var usuarioId = Guid.Parse(cadastroPayload.RootElement.GetProperty("usuario").GetProperty("id").GetString()!);

        var resposta = await SolicitarRecuperacaoAsync(client, email);
        Assert.Equal(HttpStatusCode.Accepted, resposta.StatusCode);

        await using var contexto = VivoraPostgresFixture.CreateContext(_postgres.ConnectionString);
        var notificacao = Assert.Single(await contexto.Set<Notification>().Where(n => n.RecipientUserId == usuarioId).ToListAsync());
        Assert.Equal("password_recovery", notificacao.Event);
        Assert.Equal("email", notificacao.Channel);
        Assert.Equal("pending", notificacao.DeliveryStatus);
        Assert.Equal(0, notificacao.DeliveryAttempts);
        Assert.True(notificacao.ScheduledFor <= DateTimeOffset.UtcNow); // envio imediato (não lembrete)
        Assert.Null(notificacao.SentAt);

        // SEG-L07/SEG-T03: nada de credencial no snapshot persistido da notificação.
        Assert.DoesNotMatch("[0-9a-f]{32,}", notificacao.Title);
        if (notificacao.Body is not null)
        {
            Assert.DoesNotMatch("[0-9a-f]{32,}", notificacao.Body);
            Assert.DoesNotContain("token", notificacao.Body, StringComparison.OrdinalIgnoreCase);
        }

        await using var contextoTokens = VivoraPostgresFixture.CreateContext(_postgres.ConnectionString);
        var token = Assert.Single(await contextoTokens.Set<PasswordResetToken>().Where(t => t.UserId == usuarioId).ToListAsync());
        // Transação única: o hash do token em banco não aparece em lugar nenhum da notificação.
        Assert.DoesNotContain(token.TokenHash, notificacao.Title + notificacao.Body, StringComparison.Ordinal);
    }

    /// <summary>
    /// SEG-A11 (Fase 4): e-mail inexistente não gera notificação alguma — a resposta genérica
    /// não pode vazar a existência da conta nem pela tabela de comunicações.
    /// </summary>
    [Fact]
    public async Task Deve_NaoCriarNotificacao_Quando_SolicitarRecuperacao_Com_EmailNaoRegistrado()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();

        // Coleção compartilha o banco: compara pelo delta logo após o pedido — nenhum pingo
        // novo (testes da coleção roem sequenciais, então o delta é do próprio pedido).
        await using var antes = VivoraPostgresFixture.CreateContext(_postgres.ConnectionString);
        var totalAntes = await antes.Set<Notification>().CountAsync();

        var resposta = await SolicitarRecuperacaoAsync(client, $"recup-notif-ghost-{Guid.NewGuid():N}@exemplo.com");
        Assert.Equal(HttpStatusCode.Accepted, resposta.StatusCode);

        await using var depois = VivoraPostgresFixture.CreateContext(_postgres.ConnectionString);
        Assert.Equal(totalAntes, await depois.Set<Notification>().CountAsync());
    }

    /// <summary>
    /// AC5 (redefinição feliz): token opaco válido redefine a senha (204) e consome o token
    /// (SEG-A13); a senha nova autentica e a antiga não.
    /// </summary>
    [Fact]
    public async Task Deve_RedefinirSenha_Quando_TokenDeRecuperacao_For_Valido()
    {
        var email = $"recup-ok-{Guid.NewGuid():N}@exemplo.com";
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();

        var cadastro = await CadastrarAsync(client, "Maria Oliveira", email, "senha-forte-123");
        using var cadastroPayload = JsonDocument.Parse(await cadastro.Content.ReadAsStringAsync());
        var usuarioId = Guid.Parse(cadastroPayload.RootElement.GetProperty("usuario").GetProperty("id").GetString()!);

        var valor = await SemearTokenResetAsync(usuarioId, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow.AddMinutes(30));

        var resposta = await RedefinirAsync(client, email, valor, "nova-senha-forte-1");
        Assert.Equal(HttpStatusCode.NoContent, resposta.StatusCode);

        await using (var contexto = VivoraPostgresFixture.CreateContext(_postgres.ConnectionString))
        {
            var token = await contexto.Set<PasswordResetToken>().SingleAsync(t => t.UserId == usuarioId);
            Assert.NotNull(token.UsedAt); // uso único consumido
        }

        var loginNovo = await LoginAsync(client, email, "nova-senha-forte-1");
        Assert.Equal(HttpStatusCode.OK, loginNovo.StatusCode);

        var loginVelho = await LoginAsync(client, email, "senha-forte-123");
        Assert.Equal(HttpStatusCode.UnprocessableContent, loginVelho.StatusCode);
    }

    /// <summary>
    /// SEG-A13 (uso único): token já consumido não redefine de novo — o MESMO erro genérico
    /// de token inválido (anti-sondagem) e a senha não muda.
    /// </summary>
    [Fact]
    public async Task Deve_Negar_Redefinicao_Quando_Token_For_Reutilizado()
    {
        var email = $"recup-reuso-{Guid.NewGuid():N}@exemplo.com";
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();

        var cadastro = await CadastrarAsync(client, "Maria Oliveira", email, "senha-forte-123");
        using var cadastroPayload = JsonDocument.Parse(await cadastro.Content.ReadAsStringAsync());
        var usuarioId = Guid.Parse(cadastroPayload.RootElement.GetProperty("usuario").GetProperty("id").GetString()!);

        var valor = await SemearTokenResetAsync(usuarioId, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow.AddMinutes(30));

        Assert.Equal(HttpStatusCode.NoContent, (await RedefinirAsync(client, email, valor, "nova-senha-forte-1")).StatusCode);

        var reuso = await RedefinirAsync(client, email, valor, "outra-senha-forte-2");
        Assert.Equal(HttpStatusCode.Unauthorized, reuso.StatusCode);
        using var problema = JsonDocument.Parse(await reuso.Content.ReadAsStringAsync());
        Assert.Equal("token-invalido", problema.RootElement.GetProperty("type").GetString());

        var loginMeio = await LoginAsync(client, email, "outra-senha-forte-2");
        Assert.Equal(HttpStatusCode.UnprocessableContent, loginMeio.StatusCode);
    }

    /// <summary>
    /// SEG-A13 (janela ≤ 30min): token fora da validade é recusado com o mesmo erro genérico
    /// de token inválido (reuso/expirado/desconhecido são indistinguíveis — anti-sondagem).
    /// </summary>
    [Fact]
    public async Task Deve_Negar_Redefinicao_Quando_Token_de_Recuperacao_For_Expirado()
    {
        var email = $"recup-exp-{Guid.NewGuid():N}@exemplo.com";
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();

        var cadastro = await CadastrarAsync(client, "Maria Oliveira", email, "senha-forte-123");
        using var cadastroPayload = JsonDocument.Parse(await cadastro.Content.ReadAsStringAsync());
        var usuarioId = Guid.Parse(cadastroPayload.RootElement.GetProperty("usuario").GetProperty("id").GetString()!);

        var valor = await SemearTokenResetAsync(
            usuarioId,
            DateTimeOffset.UtcNow.AddMinutes(-31),
            DateTimeOffset.UtcNow.AddMinutes(-1));

        var resposta = await RedefinirAsync(client, email, valor, "nova-senha-forte-1");
        Assert.Equal(HttpStatusCode.Unauthorized, resposta.StatusCode);
        using var problema = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        Assert.Equal("token-invalido", problema.RootElement.GetProperty("type").GetString());

        var login = await LoginAsync(client, email, "nova-senha-forte-1");
        Assert.Equal(HttpStatusCode.UnprocessableContent, login.StatusCode);
    }

    /// <summary>
    /// AC5 (escopo do token): o token de A redefine apenas a senha de A — a conta B (que
    /// reapresenta o token de A) permanece intacta; token desconhecido é o mesmo genérico.
    /// </summary>
    [Fact]
    public async Task Deve_Revogar_Apenas_Conta_Do_Token_Quando_Reapresentado_Por_Terceiro()
    {
        var emailA = $"recup-a-{Guid.NewGuid():N}@exemplo.com";
        var emailB = $"recup-b-{Guid.NewGuid():N}@exemplo.com";
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();

        var cadastroA = await CadastrarAsync(client, "Ana Almeida", emailA, "senha-forte-aaa");
        using var payloadA = JsonDocument.Parse(await cadastroA.Content.ReadAsStringAsync());
        var usuarioA = Guid.Parse(payloadA.RootElement.GetProperty("usuario").GetProperty("id").GetString()!);
        await CadastrarAsync(client, "Bruno Braga", emailB, "senha-forte-bbb");

        var valorA = await SemearTokenResetAsync(usuarioA, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow.AddMinutes(30));

        // O token de A redefine A (quem o apresenta não muda o alvo — token define a conta).
        Assert.Equal(HttpStatusCode.NoContent, (await RedefinirAsync(client, emailA, valorA, "nova-senha-forte-a")).StatusCode);

        // B não foi tocada: a senha antiga de B continua válida.
        var loginB = await LoginAsync(client, emailB, "senha-forte-bbb");
        Assert.Equal(HttpStatusCode.OK, loginB.StatusCode);

        // Token jamais emitido (forjado) é o mesmo genérico — sem enumeração.
        var forjado = await RedefinirAsync(client, emailB, new RefreshTokenGenerator().Generate(), "nova-senha-forte-x");
        Assert.Equal(HttpStatusCode.Unauthorized, forjado.StatusCode);
        using var problema = JsonDocument.Parse(await forjado.Content.ReadAsStringAsync());
        Assert.Equal("token-invalido", problema.RootElement.GetProperty("type").GetString());
    }

    /// <summary>
    /// SEG-A14: a nova senha não pode ser a atual — 422 tipado e o token PERMANECE aberto
    /// (a recusa por regra não consome o uso único; o usuário corrige no mesmo fluxo).
    /// </summary>
    [Fact]
    public async Task Deve_Negar_Redefinicao_Quando_Nova_Senha_For_Igual_A_Atual()
    {
        var email = $"recup-igual-{Guid.NewGuid():N}@exemplo.com";
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();

        var cadastro = await CadastrarAsync(client, "Maria Oliveira", email, "senha-forte-123");
        using var cadastroPayload = JsonDocument.Parse(await cadastro.Content.ReadAsStringAsync());
        var usuarioId = Guid.Parse(cadastroPayload.RootElement.GetProperty("usuario").GetProperty("id").GetString()!);

        var valor = await SemearTokenResetAsync(usuarioId, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow.AddMinutes(30));

        var resposta = await RedefinirAsync(client, email, valor, "senha-forte-123");
        Assert.Equal(HttpStatusCode.UnprocessableContent, resposta.StatusCode);
        using var problema = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        Assert.Equal("senha-igual-atual", problema.RootElement.GetProperty("type").GetString());

        await using var contexto = VivoraPostgresFixture.CreateContext(_postgres.ConnectionString);
        var token = await contexto.Set<PasswordResetToken>().SingleAsync(t => t.UserId == usuarioId);
        Assert.Null(token.UsedAt); // não consumida pela recusa SEG-A14
    }

    /// <summary>
    /// SEG-A10: concluir a redefinição revoga TODAS as sessões da conta no servidor — o
    /// refresh legítimo em mãos também para de renovar (cadastro + login = duas sessões).
    /// </summary>
    [Fact]
    public async Task Deve_Revogar_Todas_Sessoes_Quando_Completar_Redefinicao_De_Senha()
    {
        var email = $"recup-sessoes-{Guid.NewGuid():N}@exemplo.com";
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();

        var cadastro = await CadastrarAsync(client, "Maria Oliveira", email, "senha-forte-123");
        var (cookieCadastro, _) = LerCookieRefresh(cadastro);
        using var cadastroPayload = JsonDocument.Parse(await cadastro.Content.ReadAsStringAsync());
        var usuarioId = Guid.Parse(cadastroPayload.RootElement.GetProperty("usuario").GetProperty("id").GetString()!);

        var login = await LoginAsync(client, email, "senha-forte-123");
        var (cookieLogin, _) = LerCookieRefresh(login);

        var valor = await SemearTokenResetAsync(usuarioId, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow.AddMinutes(30));
        Assert.Equal(HttpStatusCode.NoContent, (await RedefinirAsync(client, email, valor, "nova-senha-forte-1")).StatusCode);

        await using (var contexto = VivoraPostgresFixture.CreateContext(_postgres.ConnectionString))
        {
            var tokens = await contexto.Set<RefreshToken>().Where(t => t.UserId == usuarioId).ToListAsync();
            Assert.Equal(2, tokens.Count);
            Assert.All(tokens, t => Assert.NotNull(t.RevokedAt)); // SEG-A10: sessões mortas no banco
        }

        var renovacao = await RenovarAsync(client, cookieLogin);
        Assert.Equal(HttpStatusCode.Unauthorized, renovacao.StatusCode);

        var renovacaoCadastro = await RenovarAsync(client, cookieCadastro);
        Assert.Equal(HttpStatusCode.Unauthorized, renovacaoCadastro.StatusCode);
    }

    /// <summary>
    /// Validação de entrada na borda (ADR-0008 regra 4): token vazio e senha fora da regra
    /// (SEG-A16: 10–128) são 400 com erros por campo, antes de qualquer regra de negócio.
    /// </summary>
    [Fact]
    public async Task Deve_Validar_Campos_Quando_Redefinicao_Com_TokenOuSenha_Invalidos()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();

        var resposta = await RedefinirAsync(client, "", "", "curta");

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
        Assert.Equal("application/problem+json", resposta.Content.Headers.ContentType?.MediaType);
        using var payload = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        var raiz = payload.RootElement;
        Assert.Equal(400, raiz.GetProperty("status").GetInt32());

        var campos = raiz.GetProperty("errors").EnumerateArray()
            .Select(e => e.GetProperty("field").GetString())
            .ToList();
        Assert.Contains("Email", campos); // PropertyName do FluentValidation — contrato da borda
        Assert.Contains("Token", campos);
        Assert.Contains("Senha", campos);
    }

    /// <summary>
    /// SEG-A12 (portão por conta): cinco falhas de credencial da conta em 15min fecham
    /// também a solicitação de recuperação — 429 tipado com Retry-After (o header vem do
    /// conversor canônico via AppError.RetryAfterSeconds).
    /// </summary>
    [Fact]
    public async Task Deve_Bloquear_Recuperacao_Quando_Conta_Estiver_No_Portao_De_Falhas()
    {
        var email = $"recup-portao-{Guid.NewGuid():N}@exemplo.com";
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();

        await CadastrarAsync(client, "Maria Oliveira", email, "senha-forte-123");
        for (var tentativa = 1; tentativa <= 5; tentativa++)
            Assert.Equal(HttpStatusCode.UnprocessableContent, (await LoginAsync(client, email, "senha-errada-999")).StatusCode);

        var resposta = await SolicitarRecuperacaoAsync(client, email);

        Assert.Equal(HttpStatusCode.TooManyRequests, resposta.StatusCode);
        using var problema = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        Assert.Equal("login-bloqueado", problema.RootElement.GetProperty("type").GetString());
        var retryAfter = Assert.Single(resposta.Headers.GetValues("Retry-After"));
        Assert.True(int.Parse(retryAfter) >= 1, $"Retry-After deve ser ≥ 1 segundo, veio {retryAfter}.");
    }

    // ─── helpers ────────────────────────────────────────────────────────────────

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

    private static async Task<HttpResponseMessage> SolicitarRecuperacaoAsync(HttpClient client, string email)
    {
        var corpo = JsonSerializer.Serialize(new { email });
        return await client.PostAsync(RecuperacaoPath, new StringContent(corpo, Encoding.UTF8, "application/json"));
    }

    private static async Task<HttpResponseMessage> RedefinirAsync(
        HttpClient client, string email, string token, string senha)
    {
        var corpo = JsonSerializer.Serialize(new { email, token, senha });
        return await client.PostAsync(RedefinicaoPath, new StringContent(corpo, Encoding.UTF8, "application/json"));
    }

    private async Task<string> SemearTokenResetAsync(
        Guid usuarioId, DateTimeOffset criadoEm, DateTimeOffset expiraEm)
    {
        // O e-mail/link é a Fase 4 (worker + Mailpit); aqui o teste lavra o token aberto no
        // banco com o mesmo gerador opaco do produto (hash SHA-256) e porta só o valor cru.
        var gerador = new RefreshTokenGenerator();
        var valor = gerador.Generate();
        var entidade = PasswordResetToken.Create(
            Guid.CreateVersion7(), usuarioId, gerador.Hash(valor), criadoEm, expiraEm);

        await using var contexto = VivoraPostgresFixture.CreateContext(_postgres.ConnectionString);
        contexto.Set<PasswordResetToken>().Add(entidade);
        await contexto.SaveChangesAsync();
        return valor;
    }

    /// <summary>POST /renovacao com o cookie do refresh + cabeçalho anti-CSRF (mesmo contrato da sessão).</summary>
    private static async Task<HttpResponseMessage> RenovarAsync(HttpClient client, string? valorRefresh)
    {
        var pedido = new HttpRequestMessage(HttpMethod.Post, "/api/identidade/sessoes/renovacao");
        if (valorRefresh is not null)
            pedido.Headers.TryAddWithoutValidation("Cookie", $"vivora_refresh={valorRefresh}");
        pedido.Headers.Add("X-Vivora-CSRF", "nonce-do-teste");
        return await client.SendAsync(pedido);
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
}
