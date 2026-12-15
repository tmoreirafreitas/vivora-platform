using Vivora.Application.Notifications.Services;

namespace Vivora.UnitTests;

/// <summary>
/// Template dos e-mails de agendamento (HU-011): assunto é o título do snapshot, o corpo carrega
/// o texto gravado e o link da página do destinatário só quando o payload o traz — nada de
/// conteúdo além do snapshot (sem dado clínico, ADR-0009 item 9).
/// </summary>
public sealed class AppointmentEmailTemplateTests
{
    private static AppointmentEmailTemplate CriarTemplate() =>
        new(new RecoveryLinkOptions("https://vivora.teste"));

    [Fact]
    public void Deve_MontarEmailComLinkAbsoluto_QuandoNotificacaoTrazCaminhoDaPagina()
    {
        var mensagem = CriarTemplate().Mount(
            "paciente@exemplo.com", "Consulta confirmada",
            "Sua consulta com Dra. Ana Souza foi confirmada para segunda-feira, 15 de dezembro de 2026 às 08:00.",
            "/minha-conta/consultas");

        Assert.Equal("paciente@exemplo.com", mensagem.Para);
        Assert.Equal("Consulta confirmada", mensagem.Assunto);
        Assert.Contains("Dra. Ana Souza", mensagem.Texto);
        Assert.Equal("https://vivora.teste/minha-conta/consultas", mensagem.Link);
        Assert.Contains("https://vivora.teste/minha-conta/consultas", mensagem.Html);
    }

    [Fact]
    public void Deve_MontarEmailSemLink_QuandoNotificacaoNaoTrazCaminho()
    {
        var mensagem = CriarTemplate().Mount(
            "paciente@exemplo.com", "Lembrete de consulta", "Lembrete da sua consulta.", null);

        Assert.Null(mensagem.Link);
        Assert.Contains("Lembrete da sua consulta.", mensagem.Texto);
        Assert.DoesNotContain("href", mensagem.Html);
    }

    [Fact]
    public void Deve_EscaparHtmlDoCorpo_QuandoNomeDaOutraParteContiverMarcacao()
    {
        var mensagem = CriarTemplate().Mount(
            "paciente@exemplo.com", "Consulta confirmada",
            "Sua consulta com <script>alerta()</script> foi confirmada.", "/minha-conta/consultas");

        Assert.DoesNotContain("<script>", mensagem.Html);
        Assert.Contains("&lt;script&gt;", mensagem.Html);
        Assert.Contains("<script>alerta()</script>", mensagem.Texto); // texto puro não escapa
    }
}
