using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Vivora.Application.Notifications.UseCases;

namespace Vivora.Infrastructure.Notifications.Workers;

/// <summary>
/// Worker in-process do canal de e-mail (ADR-0009 item 4): polling do estado persistido no
/// banco — sem broker, sem scheduler externo; sobrevive a reinício porque o estado vive na
/// tabela. Intervalo e lote têm tetos explícitos (Premissa V). Instância única assumida
/// (deploy atual); escalar horizontalmente reabre o ADR (SKIP LOCKED/bloqueio).
/// O caso de uso faz todo o trabalho; este serviço só dá o ritmo — e nunca deixa o loop
/// morrer por falha de um lote (Premissa X: comunicação é melhor esforço).
/// Em teste de host o polling fica desligado por configuração (Email:Worker:Enabled=false)
/// — os testes do canal executam o caso de uso direto com relógio controlado, e o SEG-T02
/// proíbe que hosts de teste disparem SMTP real (o Mailpit compartilhado do dev).
/// </summary>
public sealed class EmailDeliveryWorker(
    IServiceScopeFactory scopeFactory,
    TimeProvider timeProvider,
    IConfiguration configuration,
    ILogger<EmailDeliveryWorker> logger) : BackgroundService
{
    private static readonly TimeSpan IntervaloMinimo = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan IntervaloMaximo = TimeSpan.FromMinutes(5);
    // Premissa V: página tem no máximo 100 itens — o lote do worker é uma página.
    private const int LoteMaximo = 100;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var intervalo = TimeSpan.FromSeconds(
            configuration.GetValue("Email:Worker:IntervalSeconds", 15));
        if (intervalo < IntervaloMinimo) intervalo = IntervaloMinimo;
        if (intervalo > IntervaloMaximo) intervalo = IntervaloMaximo;

        var limiteDeLote = Math.Clamp(configuration.GetValue("Email:Worker:BatchSize", 50), 1, LoteMaximo);

        using var timer = new PeriodicTimer(intervalo);
        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                try
                {
                    using var escopo = scopeFactory.CreateScope();
                    var casoDeUso = escopo.ServiceProvider.GetRequiredService<EntregarEmailsPendentes>();

                    var resultado = await casoDeUso.ExecutarAsync(
                        destinatario: null,
                        agora: timeProvider.GetUtcNow(),
                        limiteDeLote: limiteDeLote,
                        cancellationToken: stoppingToken);

                    if (resultado.IsFailure)
                        logger.LogWarning(
                            "Lote do worker de e-mail reportou falha tecnica: {Erros}",
                            string.Join("; ", resultado.Errors.Select(e => e.Code)));
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception falha)
                {
                    // O loop sobrevive ao inesperado (banco fora momentaneamente): a fila
                    // persistida garante a retomada no próximo tick. Só o tipo da falha no log.
                    logger.LogError("Tick do worker de e-mail abortado: {TipoFalha}", falha.GetType().Name);
                }
            }
        }
        catch (OperationCanceledException)
        {
            // Shutdown gracioso do host — nada a reportar.
        }
    }
}
