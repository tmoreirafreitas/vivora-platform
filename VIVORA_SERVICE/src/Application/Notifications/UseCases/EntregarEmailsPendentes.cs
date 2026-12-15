using Vivora.Domain.Kernel;
using Vivora.Application.Kernel;
using Microsoft.Extensions.Logging;
using Vivora.Application.Notifications.Email;
using Vivora.Application.Notifications.Policies;
using Vivora.Application.Notifications.Repositories;
using Vivora.Application.Notifications.Services;
using Vivora.Domain.Notifications;

namespace Vivora.Application.Notifications.UseCases;

/// <summary>
/// Caso de uso do worker de e-mail (ADR-0009 itens 3/4 — e-mail melhor esforço com estado):
/// um lote limitado de pendências vencidas; para cada uma, valida a capacidade do payload
/// contra o token real (aberto e vivo — SEG-A13), resolve o endereço do destinatário na
/// hora, entrega via IEmailSender e grava a transição de estado na transação da tentativa —
/// enviado (payload limpo) | pendente com backoff agendado | failed no teto (ADR-0009 item
/// 4: retentativa LIMITADA). A falha de SMTP chega como Result de falha da porta (o
/// adaptador da Infrastructure a converte na própria borda — ADR-0008 regra 7: a Application
/// não captura exceção técnica); aqui ela é estado da tentativa, nunca sobe para o usuário
/// (Premissa X). O log traz só id da notificação e código do erro (Premissa VI: sem endereço
/// completo nem segredo). O relógio entra por parâmetro (o polling da Infrastructure lê do
/// TimeProvider; o teste controla sem sleep).
/// </summary>
public sealed class EntregarEmailsPendentes(
    IEmailNotificationWorkerRepository workerRepository,
    IEmailSender emailSender,
    RecoveryEmailTemplate template,
    AppointmentEmailTemplate appointmentTemplate,
    EmailDeliveryPolicy policy,
    ILogger<EntregarEmailsPendentes> logger,
    IUnitOfWork unitOfWork)
{
    public async Task<Result> ExecutarAsync(
        Guid? destinatario, DateTimeOffset agora, int limiteDeLote, CancellationToken cancellationToken)
    {
        // Premissa V: o lote é a primeira página da fila — tamanho entre 1 e 100.
        if (limiteDeLote is < 1 or > 100)
            throw new InvariantViolationException("O lote do worker deve estar entre 1 e 100 itens (Premissa V).");

        var pendentes = await workerRepository.GetPendentesVencidasAsync(
            destinatario, agora, pageNumber: 1, pageSize: limiteDeLote, cancellationToken);

        foreach (var notificacao in pendentes)
        {
            var resultado = await EnviarUmaAsync(notificacao, agora, cancellationToken);
            if (resultado.IsFailure)
                return resultado; // banco indisponível no meio do lote: aborta, a fila persistida retoma depois
        }

        return Result.Ok();
    }

    private async Task<Result> EnviarUmaAsync(
        Notification notificacao, DateTimeOffset agora, CancellationToken cancellationToken)
    {
        var (mensagem, diagnosticoSemMensagem) = notificacao.Event switch
        {
            Notification.Events.PasswordRecovery =>
                (await MontarMensagemRecuperacaoAsync(notificacao, agora, cancellationToken),
                    "capacidade-de-recuperacao-indisponivel"),
            var evento when Notification.Events.IsAppointmentEvent(evento) =>
                (await MontarMensagemAgendamentoAsync(notificacao, cancellationToken),
                    "destinatario-sem-email"),
            _ => (null, null),
        };

        if (diagnosticoSemMensagem is null)
        {
            // Sem template para o evento: re-tentar para sempre não resolve — a entidade
            // fecha em failed com diagnóstico (a linha persistida é o canal garantido).
            notificacao.CloseAsFailed(agora, $"evento sem template de e-mail: {notificacao.Event}");
            return await unitOfWork.CommitAsync(cancellationToken);
        }

        if (mensagem is null)
        {
            // Capacidade ausente/revogada/vencida ou destinatário sem endereço: problema
            // técnico do canal — retenta com backoff, nunca envia link quebrado.
            RegistrarFalha(notificacao, agora, diagnosticoSemMensagem);
            var registro = await unitOfWork.CommitAsync(cancellationToken);
            if (registro.IsFailure)
                return registro;

            logger.LogWarning(
                "Envio sem mensagem valida: notificacao={NotificacaoId} motivo={Codigo}",
                notificacao.Id, diagnosticoSemMensagem);
            return Result.Ok();
        }

        return await TentarEnviarAsync(notificacao, mensagem, agora, cancellationToken);
    }

    private async Task<Result> TentarEnviarAsync(
        Notification notificacao, MensagemEmail mensagem, DateTimeOffset agora,
        CancellationToken cancellationToken)
    {
        var envio = await emailSender.EnviarAsync(mensagem, cancellationToken);
        if (envio.IsFailure)
        {
            // A porta já converteu a falha técnica de SMTP em Result (ADR-0008 regra 7):
            // aqui ela é estado da tentativa — contada, com backoff, limitada pelo teto.
            var diagnostico = envio.Errors.FirstOrDefault()?.Code ?? "email-envio-falhou";
            RegistrarFalha(notificacao, agora, diagnostico);
            var registro = await unitOfWork.CommitAsync(cancellationToken);
            if (registro.IsFailure)
                return registro;

            logger.LogWarning(
                "Falha de SMTP na notificacao={NotificacaoId} tentativa={Tentativas}: {Codigo}",
                notificacao.Id, notificacao.DeliveryAttempts, diagnostico);
            return Result.Ok();
        }

        // A entidade aplica a transição inteira — inclusive descartar a capacidade do
        // payload após a entrega (limpeza do outbox).
        notificacao.MarkAsSent(agora);
        return await unitOfWork.CommitAsync(cancellationToken);
    }

    private async Task<MensagemEmail?> MontarMensagemRecuperacaoAsync(
        Notification notificacao, DateTimeOffset agora, CancellationToken cancellationToken)
    {
        if (notificacao.Payload is not { Length: > 0 } capacidade)
            return null;

        var tokenAberto = await workerRepository.HasOpenTokenAsync(
            notificacao.Id, capacidade, agora, cancellationToken);
        if (!tokenAberto)
            return null;

        var email = await workerRepository.GetUserEmailAsync(
            notificacao.RecipientUserId, cancellationToken);
        if (string.IsNullOrEmpty(email))
            return null;

        return template.Mount(new OfertaRecuperacao(email, capacidade));
    }

    /// <summary>
    /// Mensagem de agendamento (HU-011): sai do snapshot gravado (título/corpo) com o endereço
    /// resolvido na hora e o caminho da página do destinatário no payload — sem capacidade a
    /// revalidar, porque nada de uso único trafega aqui.
    /// </summary>
    private async Task<MensagemEmail?> MontarMensagemAgendamentoAsync(
        Notification notificacao, CancellationToken cancellationToken)
    {
        var email = await workerRepository.GetUserEmailAsync(
            notificacao.RecipientUserId, cancellationToken);
        if (string.IsNullOrEmpty(email))
            return null;

        return appointmentTemplate.Mount(
            email, notificacao.Title, notificacao.Body ?? notificacao.Title, notificacao.Payload);
    }

    /// <summary>
    /// Falha da tentativa: a política decide o desfecho (teto atingido fecha; senão backoff) e
    /// a entidade aplica a transição — a contagem pós-incremento é a da tentativa que falhou.
    /// </summary>
    private void RegistrarFalha(Notification notificacao, DateTimeOffset agora, string diagnostico)
    {
        var tentativas = notificacao.DeliveryAttempts + 1;
        DateTimeOffset? proximaTentativa = policy.IsPermanentlyFailed(tentativas)
            ? null
            : agora + policy.NextDelay(tentativas);

        notificacao.RegisterDeliveryFailure(agora, diagnostico, proximaTentativa);
    }
}
