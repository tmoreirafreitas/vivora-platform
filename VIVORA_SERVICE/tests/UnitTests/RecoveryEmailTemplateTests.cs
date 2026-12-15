using Vivora.Application.Notifications.Services;

namespace Vivora.UnitTests;

/// <summary>
/// Template do e-mail de recuperação (HU-002 AC5): o link nasce na PÁGINA da SPA com o
/// token no PATH (SEG-L06/SEG-T03 — nunca query), o assunto é reconhecível, o corpo não
/// carrega dado clínico (Premissa VI/SEG-L07) nem credencial de sessão, e o texto e o HTML
/// apontam para o mesmo link.
/// </summary>
public sealed class RecoveryEmailTemplateTests
{
    private static RecoveryEmailTemplate Template(string baseUrl = "https://vivora.com.br") =>
        new(new RecoveryLinkOptions(baseUrl));

    [Fact]
    public void Deve_ComporLinkNaPaginaDaSpa_Quando_MontarMensagem()
    {
        var mensagem = Template().Mount(new OfertaRecuperacao("paciente@exemplo.com", "token-opaco-43-chars"));

        Assert.Equal("paciente@exemplo.com", mensagem.Para);
        Assert.Contains("Recuperar acesso", mensagem.Assunto, StringComparison.Ordinal);

        var link = new Uri(mensagem.Link!);
        Assert.Equal("vivora.com.br", link.Host);
        Assert.Equal("/redefinir-acesso/token-opaco-43-chars", link.AbsolutePath); // token no PATH (SEG-L06)
        Assert.Equal(string.Empty, link.Query); // nunca em query (SEG-T03)
        Assert.Equal(string.Empty, link.Fragment);
    }

    [Fact]
    public void Deve_NormalizarBarraFinalDaBase_Quando_ConfigTiverBarraFinal()
    {
        var mensagem = Template("https://vivora.com.br/").Mount(new OfertaRecuperacao("a@b.com", "t-1"));

        Assert.Equal("https://vivora.com.br/redefinir-acesso/t-1", mensagem.Link);
    }

    [Fact]
    public void Deve_RepetirOMesmoLink_Quando_MontarTextoEHtml()
    {
        var mensagem = Template().Mount(new OfertaRecuperacao("a@b.com", "t-2"));

        Assert.Contains(mensagem.Link!, mensagem.Texto, StringComparison.Ordinal);
        Assert.Contains($"href=\"{mensagem.Link}\"", mensagem.Html!, StringComparison.Ordinal);
    }

    [Fact]
    public void Deve_NaoCarregarDadoClinicoNemCredencial_Quando_MontarMensagem()
    {
        var mensagem = Template().Mount(new OfertaRecuperacao("a@b.com", "t-3"));

        var corpo = mensagem.Texto + mensagem.Html + mensagem.Assunto;
        Assert.DoesNotContain("diagnóstico", corpo, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("consulta", corpo, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("cookie", corpo, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("refresh", corpo, StringComparison.OrdinalIgnoreCase);
        // O token só aparece no link — não vazando para o assunto.
        Assert.DoesNotContain("t-3", mensagem.Assunto, StringComparison.Ordinal);
    }
}
