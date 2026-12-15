using Vivora.Application.Notifications.Email;
namespace Vivora.Application.Notifications.Services;

/// <summary>
/// Base da página de redefinição por ambiente (config `Email:ClientBaseUrl` — não é segredo,
/// SEG-C01). Em dev aponta para a SPA local (http://localhost:4200).
/// </summary>
public sealed class RecoveryLinkOptions(string clientBaseUrl)
{
    public string ClientBaseUrl { get; } = clientBaseUrl;

    /// <summary>SEG-L06: o token vive no PATH da página — nunca em query.</summary>
    public string BuildLink(string tokenValue) =>
        $"{ClientBaseUrl.TrimEnd('/')}/redefinir-acesso/{tokenValue}";
}

/// <summary>Materialização do link de reset no envio: endereço real + capacidade (valor de uso único).</summary>
public sealed record OfertaRecuperacao(string Email, string ValorToken);

/// <summary>
/// Template do e-mail de recuperação de acesso (HU-002 AC5). ADR-0009 item 9 pede o modelo
/// na Infrastructure; na primeira entrega é composição pura (sem I/O), então mora na
/// Application junto do canal — o teste de conteúdo é unitário. Conteúdo: SEG-L07 (nunca
/// dado clínico), SEG-L06/SEG-T03 (link só com o token no PATH da página da SPA, nunca
/// query), sem credencial de sessão. Cópia pt-BR é dado de produto; identificadores em
/// inglês (Premissa VIII).
/// </summary>
public sealed class RecoveryEmailTemplate(RecoveryLinkOptions options)
{
    public MensagemEmail Mount(OfertaRecuperacao oferta)
    {
        var link = options.BuildLink(oferta.ValorToken);

        var texto =
            "Recebemos um pedido para redefinir a senha da sua conta VIVORA.\n\n" +
            "Use o link abaixo para escolher uma nova senha. Ele é válido por tempo limitado " +
            "e só pode ser usado uma vez.\n\n" +
            $"{link}\n\n" +
            "Se você não fez o pedido, ignore esta mensagem — sua senha não muda.";

        var html =
            "<p>Recebemos um pedido para redefinir a senha da sua conta VIVORA.</p>" +
            $"<p><a href=\"{link}\">Redefinir minha senha</a></p>" +
            "<p>O link é válido por tempo limitado e só pode ser usado uma vez. " +
            "Se você não fez o pedido, ignore esta mensagem — sua senha não muda.</p>";

        return new MensagemEmail(
            Para: oferta.Email,
            Assunto: "Recuperar acesso — VIVORA",
            Texto: texto,
            Link: link,
            Html: html);
    }
}
