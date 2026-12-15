using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Vivora.Application.Notifications.UseCases;
using Vivora.Domain.Notifications;
using Vivora.Infrastructure.Notifications.Email;
using Vivora.Infrastructure.Persistence;

namespace Vivora.IntegrationTests;

/// <summary>
/// Transporte SMTP de verdade (MailKit — ADR-0009) ponta a ponta: host real da API +
/// adaptador real + um Mailpit DESCARTÁVEL exclusivo (SEG-T02: proibido o Mailpit
/// compartilhado do dev — este container nasce e morre com a classe). Também cobre a
/// conversão da falha técnica do adaptador em Result (ADR-0008 regra 7): relay
/// indisponível nunca lança para a Application — vira código de erro que o worker persiste.
/// A imagem é a mesma do docker-compose (ADR-0012) e a UI HTTP (porta 8025) é a leitura do
/// resultado — sem parser de SMTP caseiro.
/// </summary>
[Collection("vivora-api")]
public sealed class CanalEmailSmtpIntegrationTests : IAsyncLifetime
{
    private const string CadastroPath = "/api/identidade/pacientes";
    private const string RecuperacaoPath = "/api/identidade/recuperacao";
    private const string RedefinicaoPath = "/api/identidade/recuperacao/redefinicao";

    private readonly VivoraPostgresFixture _postgres;

    private readonly IContainer _mailpit = new ContainerBuilder("axllent/mailpit")
        .WithPortBinding(1025, true) // porta aleatória no host (assignRandomHostPort) — nunca a do dev
        .WithPortBinding(8025, true)
        .Build();

    public CanalEmailSmtpIntegrationTests(VivoraPostgresFixture postgres) => _postgres = postgres;

    public Task InitializeAsync() => _mailpit.StartAsync();

    public Task DisposeAsync() => _mailpit.DisposeAsync().AsTask();

    /// <summary>
    /// Ponta a ponta do canal (AC5 + ADR-0009): pedido de recuperação → worker (caso de uso)
    /// → e-mail REAL no relay descartável → o link da mensagem redefine a senha de verdade
    /// na mesma API. Prova o trio DI/config: template (link na página, token no path —
    /// SEG-L06), SmtpOptions por configuração e o transporte MailKit.
    /// </summary>
    [Fact]
    public async Task Deve_EntregarEmailRealComLinkFuncional_Quando_WorkerUsarTransporteSmtp()
    {
        var email = $"smtp-e2e-{Guid.NewGuid():N}@exemplo.com";
        using var factory = NovoHost(EmailSmtpHost(), PortaSmtp());
        var client = factory.CreateClient();

        var cadastro = await CadastrarAsync(client, "Helena Vin", email, "senha-forte-123");
        using var payload = JsonDocument.Parse(await cadastro.Content.ReadAsStringAsync());
        var usuarioId = Guid.Parse(payload.RootElement.GetProperty("usuario").GetProperty("id").GetString()!);

        var resposta = await SolicitarRecuperacaoAsync(client, email);
        Assert.Equal(HttpStatusCode.Accepted, resposta.StatusCode);

        await ExecutarWorkerAsync(factory, usuarioId);

        var conteudo = await AguardarMensagemAsync(email);
        var link = Regex.Match(conteudo, @"https://vivora\.teste/redefinir-acesso/[A-Za-z0-9_\-]{20,}");
        Assert.True(link.Success, $"link de redefinicao ausente no e-mail: {Truncar(conteudo)}");

        var uri = new Uri(link.Value);
        Assert.Equal(string.Empty, uri.Query); // SEG-L06: token no path, nunca em query
        var segmentos = uri.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries);
        var token = segmentos[1];

        var redefinicao = await RedefinirAsync(client, email, token, "nova-senha-forte-1");
        Assert.Equal(HttpStatusCode.NoContent, redefinicao.StatusCode);

        await using var contexto = VivoraPostgresFixture.CreateContext(_postgres.ConnectionString);
        var notificacao = Assert.Single(
            await contexto.Set<Notification>().Where(n => n.RecipientUserId == usuarioId).ToListAsync());
        Assert.Equal("sent", notificacao.DeliveryStatus);
        Assert.Equal(1, notificacao.DeliveryAttempts);
        Assert.Null(notificacao.Payload); // capacidade descartada após a entrega
    }

    /// <summary>
    /// ADR-0008 regra 7 na borda da Infrastructure: relay inacessível não lança para a
    /// Application — o adaptador devolve Result de falha com código estável, que o worker
    /// persiste como tentativa (pendente + backoff). O único "SMTP" aqui é 127.0.0.1:1
    /// (recusa imediata no loopback) — nenhum relay compartilhado é tocado (SEG-T02).
    /// </summary>
    [Fact]
    public async Task Deve_ConverterFalhaTecnicaSmtpEmCodigoDeErro_Quando_RelayInacessivel()
    {
        var email = $"smtp-falha-{Guid.NewGuid():N}@exemplo.com";
        using var factory = NovoHost("127.0.0.1", porta: 1);
        var client = factory.CreateClient();

        var cadastro = await CadastrarAsync(client, "Ivan Rocha", email, "senha-forte-123");
        using var payload = JsonDocument.Parse(await cadastro.Content.ReadAsStringAsync());
        var usuarioId = Guid.Parse(payload.RootElement.GetProperty("usuario").GetProperty("id").GetString()!);

        Assert.Equal(HttpStatusCode.Accepted, (await SolicitarRecuperacaoAsync(client, email)).StatusCode);

        await ExecutarWorkerAsync(factory, usuarioId);

        await using var contexto = VivoraPostgresFixture.CreateContext(_postgres.ConnectionString);
        var notificacao = Assert.Single(
            await contexto.Set<Notification>().Where(n => n.RecipientUserId == usuarioId).ToListAsync());
        Assert.Equal("pending", notificacao.DeliveryStatus);
        Assert.Equal(1, notificacao.DeliveryAttempts);
        Assert.Equal("email-smtp-indisponivel", notificacao.LastError);
        Assert.NotNull(notificacao.NextAttemptAt);
    }

    // ── montagem ──────────────────────────────────────────────────────────────

    private static string EmailSmtpHost() => "127.0.0.1";

    private int PortaSmtp() => _mailpit.GetMappedPublicPort(1025);

    /// <summary>Host sem substituto de e-mail: o transporte SMTP real da composição é exercitado.</summary>
    private VivoraApiFactory NovoHost(string hostSmtp, int porta) => new(
        _postgres.ConnectionString,
        settings: new Dictionary<string, string?>
        {
            ["Email:ClientBaseUrl"] = "https://vivora.teste",
            ["Email:Smtp:Host"] = hostSmtp,
            ["Email:Smtp:Port"] = porta.ToString(),
            ["Email:Smtp:FromAddress"] = "no-reply@vivora.teste",
            ["Email:Smtp:TimeoutSeconds"] = "5",
        });

    private static async Task ExecutarWorkerAsync(VivoraApiFactory factory, Guid destinatario)
    {
        using var escopo = factory.Services.CreateScope();
        var casoDeUso = escopo.ServiceProvider.GetRequiredService<EntregarEmailsPendentes>();
        var resultado = await casoDeUso.ExecutarAsync(
            destinatario, DateTimeOffset.UtcNow, 50, CancellationToken.None);
        Assert.True(resultado.IsSuccess, $"worker falhou: {string.Join("; ", resultado.Errors.Select(e => e.Code))}");
    }

    /// <summary>Lê a caixa do Mailpit descartável (UI HTTP) até a mensagem do destinatário aparecer.
    /// O conteúdo volta cru — o regex do link não depende do shape interno da API.</summary>
    private async Task<string> AguardarMensagemAsync(string para)
    {
        using var http = new HttpClient
        {
            BaseAddress = new Uri($"http://127.0.0.1:{_mailpit.GetMappedPublicPort(8025)}/"),
            Timeout = TimeSpan.FromSeconds(5),
        };

        for (var tentativa = 0; tentativa < 30; tentativa++)
        {
            var lista = await http.GetStringAsync("api/v1/messages");
            using var documento = JsonDocument.Parse(lista);
            foreach (var mensagem in documento.RootElement.GetProperty("messages").EnumerateArray())
            {
                if (mensagem.GetRawText().Contains(para, StringComparison.OrdinalIgnoreCase))
                {
                    var id = mensagem.GetProperty("ID").GetString()!;
                    return await http.GetStringAsync($"api/v1/message/{id}");
                }
            }

            await Task.Delay(500);
        }

        Assert.Fail($"nenhuma mensagem para {para} chegou ao Mailpit descartavel em 15s");
        return string.Empty;
    }

    private static string Truncar(string valor) => valor.Length <= 500 ? valor : valor[..500];

    private static async Task<HttpResponseMessage> CadastrarAsync(
        HttpClient client, string nome, string email, string senha)
    {
        var resposta = await client.PostAsJsonAsync(CadastroPath, new { nome, email, senha });
        resposta.EnsureSuccessStatusCode();
        return resposta;
    }

    private static async Task<HttpResponseMessage> SolicitarRecuperacaoAsync(HttpClient client, string email)
        => await client.PostAsJsonAsync(RecuperacaoPath, new { email });

    private static async Task<HttpResponseMessage> RedefinirAsync(
        HttpClient client, string email, string token, string senha)
        => await client.PostAsJsonAsync(RedefinicaoPath, new { email, token, senha });
}
