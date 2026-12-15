using Vivora.Domain.Kernel;

namespace Vivora.Application.Notifications.Email;

/// <summary>
/// Mensagem de e-mail composta (canal melhor esforço — ADR-0009 item 3). SEG-L07: conteúdo
/// nunca clínico; SEG-L06/SEG-T03: o link de reset aponta para a PÁGINA da SPA com o token
/// no path — nunca query, nunca credencial de sessão.
/// </summary>
public sealed record MensagemEmail(
    string Para,
    string Assunto,
    string Texto,
    string? Link = null,
    string? Html = null);

/// <summary>
/// Porta de acesso ao e-mail (ADR-0009): a implementação SMTP vive na Infrastructure e
/// converte a falha técnica de transporte em falha de <see cref="Result"/> na própria
/// borda (ADR-0008 regra 7 — a Application não captura exceção técnica); em teste entra um
/// substituto (SEG-T02 — proibido o Mailpit compartilhado). O código do erro descreve o
/// canal (diagnóstico do worker) — este Result nunca chega à borda HTTP.
/// </summary>
public interface IEmailSender
{
    Task<Result> EnviarAsync(MensagemEmail mensagem, CancellationToken cancellationToken);
}
