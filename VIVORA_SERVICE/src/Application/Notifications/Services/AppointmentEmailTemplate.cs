using System.Net;
using Vivora.Application.Notifications.Email;

namespace Vivora.Application.Notifications.Services;

/// <summary>
/// Template dos e-mails de agendamento (HU-011, ADR-0009 item 9): compõe a mensagem a partir do
/// snapshot gravado na notificação (título = assunto, corpo com a outra parte e o horário já
/// formatados no fuso do profissional) — nunca dado clínico. O link é o caminho da página do
/// destinatário guardado no payload, tornado absoluto sobre a base do cliente na hora do envio.
/// Composição pura, como a de recuperação: o teste de conteúdo é unitário.
/// </summary>
public sealed class AppointmentEmailTemplate(RecoveryLinkOptions options)
{
    public MensagemEmail Mount(string email, string titulo, string corpo, string? linkPath)
    {
        var link = string.IsNullOrWhiteSpace(linkPath)
            ? null
            : $"{options.ClientBaseUrl.TrimEnd('/')}{linkPath}";

        var texto = link is null ? corpo : $"{corpo}\n\nAcesse no VIVORA: {link}";
        var paragrafo = $"<p>{WebUtility.HtmlEncode(corpo)}</p>";
        var html = link is null
            ? paragrafo
            : $"{paragrafo}<p><a href=\"{WebUtility.HtmlEncode(link)}\">Abrir no VIVORA</a></p>";

        return new MensagemEmail(
            Para: email,
            Assunto: titulo,
            Texto: texto,
            Link: link,
            Html: html);
    }
}
