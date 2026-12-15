using Vivora.Api.Profiles.Requests;
using Vivora.Api.Profiles.Validators;

namespace Vivora.UnitTests;

/// <summary>
/// AC1/AC2 (HU-003): a validação na borda do cadastro de profissional — os campos pessoais
/// seguem a política do paciente (nome, e-mail, senha 10–128) e o conselho é obrigatório nos
/// dois campos, com ao menos uma especialidade selecionada. Cada falha aponta o seu campo;
/// formato do registro e existência da especialidade não são da borda (regra de negócio).
/// </summary>
public sealed class CadastroProfissionalValidatorTests
{
    private readonly CadastroProfissionalValidator _validator = new();

    private static CadastroProfissionalRequest PedidoValido() => new(
        "Dra. Ana Souza",
        "ana@exemplo.com",
        "senha-forte-123",
        "CRM",
        "123456-MS",
        [Guid.NewGuid()]);

    [Fact]
    public void Deve_AceitarPedido_QuandoTodosOsCamposForemValidos()
    {
        var resultado = _validator.Validate(PedidoValido());

        Assert.True(resultado.IsValid);
        Assert.Empty(resultado.Errors);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Deve_RejeitarNomeConselho_QuandoConselhoForVazioOuApenasEspacos(string nomeConselho)
    {
        var pedido = PedidoValido() with { NomeConselho = nomeConselho };

        var resultado = _validator.Validate(pedido);

        Assert.False(resultado.IsValid);
        Assert.Contains(resultado.Errors, erro => erro.PropertyName == "NomeConselho");
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Deve_RejeitarRegistroConselho_QuandoRegistroForVazioOuApenasEspacos(string registro)
    {
        var pedido = PedidoValido() with { RegistroConselho = registro };

        var resultado = _validator.Validate(pedido);

        Assert.False(resultado.IsValid);
        Assert.Contains(resultado.Errors, erro => erro.PropertyName == "RegistroConselho");
    }

    [Fact]
    public void Deve_RejeitarEspecialidades_QuandoListaForVaziaOuNula()
    {
        var vazia = _validator.Validate(PedidoValido() with { Especialidades = [] });
        var nula = _validator.Validate(PedidoValido() with { Especialidades = null });

        Assert.False(vazia.IsValid);
        Assert.Contains(vazia.Errors, erro => erro.PropertyName == "Especialidades");
        Assert.False(nula.IsValid);
        Assert.Contains(nula.Errors, erro => erro.PropertyName == "Especialidades");
    }

    [Fact]
    public void Deve_RejeitarEspecialidades_QuandoListaExcederOTetoDefensivo()
    {
        var pedido = PedidoValido() with
        {
            Especialidades = Enumerable.Range(0, 101).Select(_ => Guid.NewGuid()).ToList(),
        };

        var resultado = _validator.Validate(pedido);

        Assert.False(resultado.IsValid);
        Assert.Contains(resultado.Errors, erro => erro.PropertyName == "Especialidades");
    }

    [Fact]
    public void Deve_RejeitarSenha_QuandoSenhaEstiverForaDaPoliticaCompartilhada()
    {
        var resultado = _validator.Validate(PedidoValido() with { Senha = "senha1234" });

        Assert.False(resultado.IsValid);
        Assert.Contains(resultado.Errors, erro => erro.PropertyName == "Senha");
    }
}
