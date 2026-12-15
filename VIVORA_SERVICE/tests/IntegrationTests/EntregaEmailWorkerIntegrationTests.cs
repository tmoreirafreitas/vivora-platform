using Vivora.Domain.Kernel;
using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Vivora.Application.Notifications.Email;
using Vivora.Application.Notifications.UseCases;
using Vivora.Domain.Notifications;
using Vivora.Infrastructure.Persistence;

namespace Vivora.IntegrationTests;

/// <summary>
/// Worker de e-mail (ADR-0009 itens 3/4 — Fase 4b) atravessando o host e o banco real:
/// o caso de uso do canal lê pendentes vencidos pela porta do worker (ix_notifications_pending),
/// resolve o link SÓ no envio (SEG-T03: nada de token no snapshot persistido), entrega via porta
/// IEmailSender (substituto de SMTP conforme SEG-T02 — nunca o Mailpit compartilhado) e grava o
/// estado enviado/pendente-com-backoff/failed com tentativas limitadas. Idempotência: reler o
/// mesmo item não duplica envio. Relógio fake — teste sem sleep.
/// </summary>
[Collection("vivora-api")]
public sealed class EntregaEmailWorkerIntegrationTests
{
    private const string CadastroPath = "/api/identidade/pacientes";
    private const string RecuperacaoPath = "/api/identidade/recuperacao";
    private const string RedefinicaoPath = "/api/identidade/recuperacao/redefinicao";

    private readonly VivoraPostgresFixture _postgres;

    public EntregaEmailWorkerIntegrationTests(VivoraPostgresFixture postgres) => _postgres = postgres;

    /// <summary>
    /// ADR-0009 item 4 (e-mail melhor esforço entregue): pedido de recuperação cria a
    /// notificação pendente; o worker roda e o e-mail chega — destinatário, assunto e link
    /// apontando para a PÁGINA da SPA com o token no PATH (SEG-L06), com o valor que o
    /// endpoint de redefinição aceita de verdade (ponta a ponta).
    /// </summary>
    [Fact]
    public async Task Deve_EntregarEmailDeRecuperacao_Quando_WorkerRoler_Com_NotificacaoPendenteVencida()
    {
        var email = $"worker-ok-{Guid.NewGuid():N}@exemplo.com";
        var relogio = new RelogioFake(DateTimeOffset.UtcNow);
        var factory = NovoHost(email, relogio);
        var client = factory.CreateClient();

        var cadastro = await CadastrarAsync(client, "Ana Souza", email, "senha-forte-123");
        using var payload = JsonDocument.Parse(await cadastro.Content.ReadAsStringAsync());
        var usuarioId = Guid.Parse(payload.RootElement.GetProperty("usuario").GetProperty("id").GetString()!);

        var resposta = await SolicitarRecuperacaoAsync(client, email);
        Assert.Equal(HttpStatusCode.Accepted, resposta.StatusCode);

        await ExecutarWorkerAsync(factory, relogio, usuarioId);

        var mensagem = Assert.Single(RecordingEmailSender.Enviadas, m => m.Para == email);
        Assert.Contains("Recuperar acesso", mensagem.Assunto, StringComparison.OrdinalIgnoreCase);
        Assert.NotNull(mensagem.Link);
        var link = new Uri(mensagem.Link!);
        Assert.Equal("", link.Query); // SEG-L06: token só no path, nunca em query
        Assert.StartsWith("https://vivora.teste", mensagem.Link!, StringComparison.Ordinal);

        // Ponta a ponta: o token do link é o que o endpoint de redefinição aceita.
        var tokenNoLink = SegmentsDoPathUnico(link);
        var redefinicao = await RedefinirAsync(client, email, tokenNoLink, "nova-senha-forte-1");
        Assert.Equal(HttpStatusCode.NoContent, redefinicao.StatusCode);

        // Estado persistido: enviado, com tentativa contada e sem nova tentativa agendada.
        await using var contexto = VivoraPostgresFixture.CreateContext(_postgres.ConnectionString);
        var notificacao = Assert.Single(
            await contexto.Set<Notification>().Where(n => n.RecipientUserId == usuarioId).ToListAsync());
        Assert.Equal("sent", notificacao.DeliveryStatus);
        Assert.Equal(1, notificacao.DeliveryAttempts);
        Assert.NotNull(notificacao.SentAt);
        Assert.Null(notificacao.NextAttemptAt);

        factory.Dispose();
    }

    /// <summary>
    /// SEG-T03/SEG-A13: sem token aberto (não existe ou já venceu), o link não pode nascer —
    /// o envio falha como problema técnico do canal (pendente com retentativa), nunca um
    /// e-mail quebrado ou sem link. O token vencido aqui nasce por semeadura direta com
    /// expiração no passado (o mesmo mecanismo dos testes de recuperação).
    /// </summary>
    [Fact]
    public async Task Deve_NaoEnviarLink_Quando_NaoHouver_TokenAbertoParaAConta()
    {
        var email = $"worker-sem-token-{Guid.NewGuid():N}@exemplo.com";
        var relogio = new RelogioFake(DateTimeOffset.UtcNow);
        var factory = NovoHost(email, relogio);
        var client = factory.CreateClient();

        var cadastro = await CadastrarAsync(client, "Bruno Lima", email, "senha-forte-123");
        using var payload = JsonDocument.Parse(await cadastro.Content.ReadAsStringAsync());
        var usuarioId = Guid.Parse(payload.RootElement.GetProperty("usuario").GetProperty("id").GetString()!);

        // O cenário é o vencimento entre a gravação e o envio: o token nasce com janela de
        // 30min (AC5); ao avançar o relógio fake além dela, a capacidade do payload deixa
        // de apontar para um token aberto — o worker não pode compor link quebrado.
        await SolicitarRecuperacaoAsync(client, email);

        relogio.Avancar(TimeSpan.FromMinutes(31));
        await ExecutarWorkerAsync(factory, relogio, usuarioId);

        Assert.DoesNotContain(RecordingEmailSender.Enviadas, m => m.Para == email); // nenhum e-mail quebrado

        await using var verificacao = VivoraPostgresFixture.CreateContext(_postgres.ConnectionString);
        var notificacao = Assert.Single(
            await verificacao.Set<Notification>().Where(n => n.RecipientUserId == usuarioId).ToListAsync());
        Assert.Equal("pending", notificacao.DeliveryStatus); // problema técnico → retenta
        Assert.Equal(1, notificacao.DeliveryAttempts);
        Assert.NotNull(notificacao.NextAttemptAt);
        Assert.NotNull(notificacao.LastError); // diagnóstico presente (Premissa VI: sem dado sensível)

        factory.Dispose();
    }

    /// <summary>
    /// ADR-0009 item 3 (retentativa com backoff): falha do SMTP não apaga a notificação —
    /// vira pendente com tentativa contada e próxima tentativa AGENDADA no futuro (relógio
    /// fake prova a janela); só volta a ser elegível depois do vencimento do backoff.
    /// </summary>
    [Fact]
    public async Task Deve_AgendarRetentativaComBackoff_Quando_EmailFalhar()
    {
        var email = $"worker-falha-{Guid.NewGuid():N}@exemplo.com";
        var relogio = new RelogioFake(DateTimeOffset.UtcNow);
        var factory = NovoHost(email, relogio);
        var client = factory.CreateClient();

        var cadastro = await CadastrarAsync(client, "Caio Dias", email, "senha-forte-123");
        using var payload = JsonDocument.Parse(await cadastro.Content.ReadAsStringAsync());
        var usuarioId = Guid.Parse(payload.RootElement.GetProperty("usuario").GetProperty("id").GetString()!);

        await SolicitarRecuperacaoAsync(client, email);
        RecordingEmailSender.RegistrarFalha(email);

        var agoraAntesDaPrimeira = relogio.GetUtcNow();
        await ExecutarWorkerAsync(factory, relogio, usuarioId);

        await using var contexto = VivoraPostgresFixture.CreateContext(_postgres.ConnectionString);
        var primeira = Assert.Single(
            await contexto.Set<Notification>().Where(n => n.RecipientUserId == usuarioId).ToListAsync());
        Assert.Equal("pending", primeira.DeliveryStatus);
        Assert.Equal(1, primeira.DeliveryAttempts);
        Assert.True(primeira.NextAttemptAt > agoraAntesDaPrimeira); // janela no futuro

        // Dentro da janela de backoff o item NON é elegível — nova rodada não reconta.
        await ExecutarWorkerAsync(factory, relogio, usuarioId);
        await using var dentro = VivoraPostgresFixture.CreateContext(_postgres.ConnectionString);
        var intocada = Assert.Single(
            await dentro.Set<Notification>().Where(n => n.RecipientUserId == usuarioId).ToListAsync());
        Assert.Equal(1, intocada.DeliveryAttempts);

        factory.Dispose();
    }

    /// <summary>
    /// ADR-0009 item 4 (retentativa LIMITADA): esgotadas as tentativas máximas, a notificação
    /// fecha em `failed` — o worker para de tentar e o canal garantido (a linha persistida)
    /// fica como prova do evento.
    /// </summary>
    [Fact]
    public async Task Deve_MarcarComoFalha_Quando_EsgotarOTetoDeTentativas()
    {
        var email = $"worker-esgotou-{Guid.NewGuid():N}@exemplo.com";
        var relogio = new RelogioFake(DateTimeOffset.UtcNow);
        var factory = NovoHost(email, relogio);
        var client = factory.CreateClient();

        var cadastro = await CadastrarAsync(client, "Dora Reis", email, "senha-forte-123");
        using var payload = JsonDocument.Parse(await cadastro.Content.ReadAsStringAsync());
        var usuarioId = Guid.Parse(payload.RootElement.GetProperty("usuario").GetProperty("id").GetString()!);

        await SolicitarRecuperacaoAsync(client, email);
        RecordingEmailSender.RegistrarFalha(email);

        // Avança além do backoff mais longo do ladders possíveis (1h) entre as rodadas.
        for (var tentativa = 1; tentativa <= 5; tentativa++)
        {
            await ExecutarWorkerAsync(factory, relogio, usuarioId);
            relogio.Avancar(TimeSpan.FromHours(1));
        }

        await using var contexto = VivoraPostgresFixture.CreateContext(_postgres.ConnectionString);
        var notificacao = Assert.Single(
            await contexto.Set<Notification>().Where(n => n.RecipientUserId == usuarioId).ToListAsync());
        Assert.Equal("failed", notificacao.DeliveryStatus);
        Assert.Equal(5, notificacao.DeliveryAttempts);
        Assert.Null(notificacao.SentAt);

        factory.Dispose();
    }

    /// <summary>
    /// ADR-0009 item 4 (retentativa LIMITADA): fechada em `failed` no teto, a linha é terminal —
    /// a rodada seguinte do worker não a relê nem conta nova tentativa (a fila de pendentes só
    /// tem quem ainda pode ser entregue; `failed` com próxima tentativa nula não volta nunca).
    /// </summary>
    [Fact]
    public async Task Deve_NaoRetentarAposOFechamento_QuandoWorkerRolerNovamenteAposOTeto()
    {
        var email = $"worker-fechou-{Guid.NewGuid():N}@exemplo.com";
        var relogio = new RelogioFake(DateTimeOffset.UtcNow);
        var factory = NovoHost(email, relogio);
        var client = factory.CreateClient();

        var cadastro = await CadastrarAsync(client, "Fabio Luz", email, "senha-forte-123");
        using var payload = JsonDocument.Parse(await cadastro.Content.ReadAsStringAsync());
        var usuarioId = Guid.Parse(payload.RootElement.GetProperty("usuario").GetProperty("id").GetString()!);

        await SolicitarRecuperacaoAsync(client, email);
        RecordingEmailSender.RegistrarFalha(email);

        for (var tentativa = 1; tentativa <= 5; tentativa++)
        {
            await ExecutarWorkerAsync(factory, relogio, usuarioId);
            relogio.Avancar(TimeSpan.FromHours(1));
        }

        await ExecutarWorkerAsync(factory, relogio, usuarioId);
        relogio.Avancar(TimeSpan.FromHours(2));
        await ExecutarWorkerAsync(factory, relogio, usuarioId);

        await using var contexto = VivoraPostgresFixture.CreateContext(_postgres.ConnectionString);
        var notificacao = Assert.Single(
            await contexto.Set<Notification>().Where(n => n.RecipientUserId == usuarioId).ToListAsync());
        Assert.Equal("failed", notificacao.DeliveryStatus);
        Assert.Equal(5, notificacao.DeliveryAttempts);

        factory.Dispose();
    }

    /// <summary>
    /// ADR-0009 item 4 (idempotência): reler o mesmo item não duplica envio — enviado não
    /// volta para a fila e uma segunda rodada não toca nele.
    /// </summary>
    [Fact]
    public async Task Deve_NaoReenviar_Quando_NotificacaoJaTiverSidoEnviada()
    {
        var email = $"worker-idempotente-{Guid.NewGuid():N}@exemplo.com";
        var relogio = new RelogioFake(DateTimeOffset.UtcNow);
        var factory = NovoHost(email, relogio);
        var client = factory.CreateClient();

        var cadastro = await CadastrarAsync(client, "Elisa Pena", email, "senha-forte-123");
        using var payload = JsonDocument.Parse(await cadastro.Content.ReadAsStringAsync());
        var usuarioId = Guid.Parse(payload.RootElement.GetProperty("usuario").GetProperty("id").GetString()!);

        await SolicitarRecuperacaoAsync(client, email);
        await ExecutarWorkerAsync(factory, relogio, usuarioId);
        var enviadasNaPrimeira = RecordingEmailSender.Enviadas.Count(m => m.Para == email);

        await ExecutarWorkerAsync(factory, relogio, usuarioId);

        Assert.Equal(enviadasNaPrimeira, RecordingEmailSender.Enviadas.Count(m => m.Para == email));
        Assert.Equal(1, enviadasNaPrimeira);

        await using var contexto = VivoraPostgresFixture.CreateContext(_postgres.ConnectionString);
        var notificacao = Assert.Single(
            await contexto.Set<Notification>().Where(n => n.RecipientUserId == usuarioId).ToListAsync());
        Assert.Equal("sent", notificacao.DeliveryStatus);
        Assert.Equal(1, notificacao.DeliveryAttempts);

        factory.Dispose();
    }

    /// <summary>
    /// Premissa V (lote limitado) + vencimento: item do futuro (scheduled_for à frente ou
    /// next_attempt_at à frente) não entra no lote de agora.
    /// </summary>
    [Fact]
    public async Task Deve_IgnorarNotificacao_Quando_ElaAindaNaoVenceu()
    {
        var email = $"worker-futuro-{Guid.NewGuid():N}@exemplo.com";
        var relogio = new RelogioFake(DateTimeOffset.UtcNow);
        var factory = NovoHost(email, relogio);
        var client = factory.CreateClient();

        var cadastro = await CadastrarAsync(client, "Fernanda Paz", email, "senha-forte-123");
        using var payload = JsonDocument.Parse(await cadastro.Content.ReadAsStringAsync());
        var usuarioId = Guid.Parse(payload.RootElement.GetProperty("usuario").GetProperty("id").GetString()!);

        await using (var contexto = VivoraPostgresFixture.CreateContext(_postgres.ConnectionString))
        {
            contexto.Set<Notification>().Add(Notification.ParaRecuperacaoDeAcesso(
                Guid.CreateVersion7(), usuarioId, relogio.GetUtcNow().AddHours(2), $"cap-{Guid.NewGuid():N}"));
            await contexto.SaveChangesAsync();
        }

        await ExecutarWorkerAsync(factory, relogio, usuarioId);

        Assert.DoesNotContain(RecordingEmailSender.Enviadas, m => m.Para == email);

        await using var contexto2 = VivoraPostgresFixture.CreateContext(_postgres.ConnectionString);
        var notificacao = Assert.Single(
            await contexto2.Set<Notification>().Where(n => n.RecipientUserId == usuarioId).ToListAsync());
        Assert.Equal("pending", notificacao.DeliveryStatus);
        Assert.Equal(0, notificacao.DeliveryAttempts);

        factory.Dispose();
    }

    /// <summary>
    /// Isolamento por destinatário (também usado pelos testes acima): o filtro por conta
    /// nunca arrasta pendências de outras contas para o lote.
    /// </summary>
    [Fact]
    public async Task Deve_ProcessarSomenteAContaFiltrada_Quando_ExecutarWorkerParaUmaConta()
    {
        var emailAlvo = $"worker-alvo-{Guid.NewGuid():N}@exemplo.com";
        var emailVizinha = $"worker-vizinha-{Guid.NewGuid():N}@exemplo.com";
        var relogio = new RelogioFake(DateTimeOffset.UtcNow);
        var factory = NovoHost(emailAlvo, relogio);
        var client = factory.CreateClient();

        var cadastroAlvo = await CadastrarAsync(client, "Alvo Silva", emailAlvo, "senha-forte-123");
        using var payloadAlvo = JsonDocument.Parse(await cadastroAlvo.Content.ReadAsStringAsync());
        var alvoId = Guid.Parse(payloadAlvo.RootElement.GetProperty("usuario").GetProperty("id").GetString()!);

        var cadastroVizinha = await CadastrarAsync(client, "Vizinha Costa", emailVizinha, "senha-forte-123");
        using var payloadVizinha = JsonDocument.Parse(await cadastroVizinha.Content.ReadAsStringAsync());
        var vizinhaId = Guid.Parse(payloadVizinha.RootElement.GetProperty("usuario").GetProperty("id").GetString()!);

        await SolicitarRecuperacaoAsync(client, emailAlvo);
        await SolicitarRecuperacaoAsync(client, emailVizinha);

        await ExecutarWorkerAsync(factory, relogio, alvoId);

        Assert.Single(RecordingEmailSender.Enviadas, m => m.Para == emailAlvo);
        Assert.DoesNotContain(RecordingEmailSender.Enviadas, m => m.Para == emailVizinha);

        await using var contexto = VivoraPostgresFixture.CreateContext(_postgres.ConnectionString);
        var vizinha = Assert.Single(
            await contexto.Set<Notification>().Where(n => n.RecipientUserId == vizinhaId).ToListAsync());
        Assert.Equal("pending", vizinha.DeliveryStatus);

        factory.Dispose();
    }

    // ── montagem ──────────────────────────────────────────────────────────────

    /// <summary>
    /// Host com relógio fake e IEmailSender substituto (SEG-T02: substituto de SMTP em teste,
    /// nunca o Mailpit compartilhado). A política/config do canal entra por settings.
    /// </summary>
    private VivoraApiFactory NovoHost(string emailDaConta, RelogioFake relogio) => new(
        _postgres.ConnectionString,
        settings: new Dictionary<string, string?>
        {
            ["Email:ClientBaseUrl"] = "https://vivora.teste",
            ["Email:MaxAttempts"] = "5",
            ["Email:BackoffMinutes"] = "1,5,15,60",
        },
        configureTestServices: servicos =>
        {
            servicos.AddSingleton<TimeProvider>(relogio);
            servicos.AddSingleton<IEmailSender>(sp => new RecordingEmailSender());
        });

    private static async Task ExecutarWorkerAsync(
        VivoraApiFactory factory, RelogioFake relogio, Guid destinatario)
    {
        using var escopo = factory.Services.CreateScope();
        var casoDeUso = escopo.ServiceProvider.GetRequiredService<EntregarEmailsPendentes>();
        var resultado = await casoDeUso.ExecutarAsync(
            destinatario, agora: relogio.GetUtcNow(), limiteDeLote: 50, CancellationToken.None);
        Assert.True(resultado.IsSuccess, $"worker falhou: {string.Join("; ", resultado.Errors.Select(e => e.Code))}");
    }

    private static async Task<HttpResponseMessage> CadastrarAsync(
        HttpClient client, string nome, string email, string senha)
    {
        var resposta = await client.PostAsJsonAsync(CadastroPath, new { nome, email, senha });
        resposta.EnsureSuccessStatusCode(); // falha de montagem fala claro, não vira KeyNotFound adiante
        return resposta;
    }

    private static async Task<HttpResponseMessage> SolicitarRecuperacaoAsync(HttpClient client, string email)
        => await client.PostAsJsonAsync(RecuperacaoPath, new { email });

    private static async Task<HttpResponseMessage> RedefinirAsync(
        HttpClient client, string email, string token, string senha)
        => await client.PostAsJsonAsync(RedefinicaoPath, new { email, token, senha });

    private static string SegmentsDoPathUnico(Uri link)
    {
        var segmentos = link.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(2, segmentos.Length); // redefinir-acesso/{token}
        Assert.Equal("redefinir-acesso", segmentos[0]);
        return segmentos[1];
    }
}

/// <summary>
/// Substituto de SMTP para testes (SEG-T02): registra o que foi enviado e pode simular
/// falha de entrega por destinatário devolvendo Result de falha — exatamente o contrato do
/// adaptador real, que converte exceção técnica na própria borda (ADR-0008 regra 7).
/// Estático porque o host de teste pode re-executar o hook de composição — a lista
/// sobrevive à recriação do host.
/// </summary>
internal sealed class RecordingEmailSender : IEmailSender
{
    private static readonly ConcurrentBag<MensagemEmail> Enviadas_ = new();
    private static readonly ConcurrentBag<string> FalhasSimuladas = new();

    public static IReadOnlyCollection<MensagemEmail> Enviadas => Enviadas_;

    public static void RegistrarFalha(string para) => FalhasSimuladas.Add(para);

    public Task<Result> EnviarAsync(MensagemEmail mensagem, CancellationToken cancellationToken)
    {
        if (FalhasSimuladas.Contains(mensagem.Para))
            return Task.FromResult(Result.Fail(new AppError(
                ErrorClass.BusinessRule, "smtp-simulado-indisponivel", "smtp simulado indisponível")));

        Enviadas_.Add(mensagem);
        return Task.FromResult(Result.Ok());
    }
}
