using Vivora.Api.Identity.Requests;
using Vivora.Api.Identity.Validators;

namespace Vivora.UnitTests;

/// <summary>
/// AC1 (HU-002): a validação na borda do cadastro de paciente — nome não vazio (nem apenas
/// espaços), e-mail em formato válido (após trim, pois a normalização é trim+minúsculas) e
/// senha de 10 a 128 caracteres. A validação é FluentValidation na borda (ADR-0008 regra 4);
/// cada falha aponta para o seu campo e o caso de uso não revalida formato.
/// </summary>
public sealed class CadastroPacienteValidatorTests
{
    private readonly CadastroPacienteValidator _validator = new();

    [Fact]
    public void Deve_AceitarPedido_QuandoNomeEmailESenhaForemValidos()
    {
        var pedido = new CadastroPacienteRequest("Maria Oliveira", "maria@exemplo.com", "senha-forte-123");

        var resultado = _validator.Validate(pedido);

        Assert.True(resultado.IsValid);
        Assert.Empty(resultado.Errors);
    }

    [Fact]
    public void Deve_RejeitarNome_QuandoNomeForVazioOuApenasEspacos()
    {
        var vazio = _validator.Validate(new CadastroPacienteRequest("", "maria@exemplo.com", "senha-forte-123"));
        var espacos = _validator.Validate(new CadastroPacienteRequest("   ", "maria@exemplo.com", "senha-forte-123"));

        Assert.False(vazio.IsValid);
        Assert.Contains(vazio.Errors, erro => erro.PropertyName == "Nome");
        Assert.False(espacos.IsValid);
        Assert.Contains(espacos.Errors, erro => erro.PropertyName == "Nome");
    }

    [Fact]
    public void Deve_RejeitarEmail_QuandoEmailNaoTiverFormatoValido()
    {
        var semArroba = _validator.Validate(new CadastroPacienteRequest("Maria", "sem-arroba", "senha-forte-123"));
        var semDominio = _validator.Validate(new CadastroPacienteRequest("Maria", "@exemplo", "senha-forte-123"));
        var semLocal = _validator.Validate(new CadastroPacienteRequest("Maria", "maria@", "senha-forte-123"));

        Assert.False(semArroba.IsValid);
        Assert.Contains(semArroba.Errors, erro => erro.PropertyName == "Email");
        Assert.False(semDominio.IsValid);
        Assert.Contains(semDominio.Errors, erro => erro.PropertyName == "Email");
        Assert.False(semLocal.IsValid);
        Assert.Contains(semLocal.Errors, erro => erro.PropertyName == "Email");
    }

    [Fact]
    public void Deve_AceitarEmail_QuandoEmailTiverEspacosExtremos()
    {
        // A normalização (trim + minúsculas) acontece no caso de uso (AC1); a borda tolera
        // espaços nas extremidades e valida o formato do valor já aparado.
        var pedido = new CadastroPacienteRequest("Maria", "  Maria@Exemplo.COM  ", "senha-forte-123");

        var resultado = _validator.Validate(pedido);

        Assert.True(resultado.IsValid);
    }

    [Fact]
    public void Deve_RejeitarSenha_QuandoSenhaTiverMenosDeDezCaracteres()
    {
        var resultado = _validator.Validate(new CadastroPacienteRequest("Maria", "maria@exemplo.com", "senha1234"));

        Assert.False(resultado.IsValid);
        Assert.Contains(resultado.Errors, erro => erro.PropertyName == "Senha");
    }

    [Fact]
    public void Deve_RejeitarSenha_QuandoSenhaExcederOLimiteSuperior()
    {
        var senhaLonga = new string('a', 129);

        var resultado = _validator.Validate(new CadastroPacienteRequest("Maria", "maria@exemplo.com", senhaLonga));

        Assert.False(resultado.IsValid);
        Assert.Contains(resultado.Errors, erro => erro.PropertyName == "Senha");
    }

    [Fact]
    public void Deve_AceitarSenha_QuandoSenhaEstiverNosLimitesDaPolitica()
    {
        var minima = new string('a', 10);
        var maxima = new string('a', 128);

        Assert.True(_validator.Validate(new CadastroPacienteRequest("Maria", "maria@exemplo.com", minima)).IsValid);
        Assert.True(_validator.Validate(new CadastroPacienteRequest("Maria", "maria@exemplo.com", maxima)).IsValid);
    }
}
