using Vivora.Domain.Kernel;
using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;
using Vivora.Application.Notifications.Email;

namespace Vivora.Infrastructure.Notifications.Email;

/// <summary>
/// Transporte SMTP do canal de e-mail (ADR-0009: "o acesso a e-mail é uma abstração com
/// implementação SMTP nesta entrega") — MailKit, decidido no kickoff (2026-12-09): o
/// SmtpClient do BCL é desaconselhado pela Microsoft para produção (sem AUTH moderno,
/// sem timeout confiável em connect). Conexão por mensagem com timeout explícito — um
/// relay lento não ocupa o worker indefinidamente (ADR-0009 [negativas]).
/// ADR-0008 regra 7: a falha técnica de transporte nasce e morre AQUI — o adaptador a
/// converte em Result de falha na própria borda (a Application não captura exceção); o
/// código do erro é o diagnóstico que o worker persiste em last_error (sem segredo, sem
/// endereço completo — Premissa VI).
/// SEG-C01: host/porta/credenciais vêm de configuração/variável de ambiente; a senha
/// nunca é comitada. Em teste, quem implementa IEmailSender é um substituto (SEG-T02) —
/// este tipo só é exercitado contra SMTP de verdade no teste descartável (Mailpit próprio).
/// </summary>
internal sealed class SmtpEmailSender(SmtpOptions options) : IEmailSender
{
    public async Task<Result> EnviarAsync(MensagemEmail mensagem, CancellationToken cancellationToken)
    {
        MimeMessage mime;
        try
        {
            mime = new MimeMessage();
            mime.From.Add(new MailboxAddress(options.FromDisplayName, options.FromAddress));
            mime.To.Add(MailboxAddress.Parse(mensagem.Para));
            mime.Subject = mensagem.Assunto;

            var corpo = new BodyBuilder();
            if (!string.IsNullOrEmpty(mensagem.Texto))
                corpo.TextBody = mensagem.Texto;
            if (!string.IsNullOrEmpty(mensagem.Html))
                corpo.HtmlBody = mensagem.Html;
            mime.Body = corpo.ToMessageBody();
        }
        catch (ArgumentException)
        {
            // Endereço do destinatário ilegível — falha de dado, não do relay.
            return Result.Fail(new AppError(
                ErrorClass.BusinessRule, "email-destinatario-invalido",
                "O endereço do destinatário não é entregável."));
        }

        try
        {
            using var client = new SmtpClient { Timeout = options.TimeoutSeconds * 1000 };

            var seguranca = options.UseStartTls ? SecureSocketOptions.StartTls : SecureSocketOptions.None;
            await client.ConnectAsync(options.Host, options.Port, seguranca, cancellationToken);

            if (!string.IsNullOrEmpty(options.UserName))
                await client.AuthenticateAsync(options.UserName, options.Password ?? string.Empty, cancellationToken);

            await client.SendAsync(mime, cancellationToken);
            await client.DisconnectAsync(true, cancellationToken);

            return Result.Ok();
        }
        catch (Exception falha) when (falha is not OperationCanceledException)
        {
            // Falha técnica do relay (conexão, AUTH, protocolo): vira estado da tentativa no
            // worker — nunca sobe para o usuário. Só o tipo da falha sai daqui (Premissa VI).
            return Result.Fail(new AppError(
                ErrorClass.BusinessRule, "email-smtp-indisponivel",
                $"O canal de e-mail não entregou a mensagem ({falha.GetType().Name})."));
        }
    }
}

/// <summary>Parâmetros de SMTP — não são segredos exceto a senha (SEG-C01: valores só por env).</summary>
public sealed class SmtpOptions(
    string host,
    int port,
    string fromAddress,
    string fromDisplayName,
    string? userName,
    string? password,
    bool useStartTls,
    int timeoutSeconds)
{
    public string Host { get; } = host;
    public int Port { get; } = port;
    public string FromAddress { get; } = fromAddress;
    public string FromDisplayName { get; } = fromDisplayName;
    public string? UserName { get; } = userName;
    public string? Password { get; } = password;
    public bool UseStartTls { get; } = useStartTls;
    public int TimeoutSeconds { get; } = timeoutSeconds;
}
