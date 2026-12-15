using Vivora.Api.Profiles.Requests;
using Vivora.Api.Profiles.Validators;

namespace Vivora.UnitTests;

/// <summary>
/// HU-004 AC1: a validação na borda de salvar o perfil — cidade obrigatória (não vazia nem
/// só espaços, espelhando o FluentValidation do cadastro) e ao menos uma especialidade,
/// com o teto defensivo de 100. Região e endereço são opcionais; a existência da
/// especialidade no catálogo ativo é regra de negócio, não da borda.
/// </summary>
public sealed class SalvarMeuPerfilValidatorTests
{
    private readonly SalvarMeuPerfilValidator _validator = new();

    private static SalvarMeuPerfilRequest PedidoValido() => new(
        [Guid.NewGuid()], "Campo Grande", "Centro", "Rua das Flores, 100");

    [Fact]
    public void Deve_AceitarPedido_QuandoCidadeEEspecialidadeInformadas()
    {
        var resultado = _validator.Validate(PedidoValido());

        Assert.True(resultado.IsValid);
        Assert.Empty(resultado.Errors);
    }

    [Fact]
    public void Deve_AceitarPedido_QuandoOpcionaisEstiveremAusentes()
    {
        var resultado = _validator.Validate(PedidoValido() with { Regiao = null, Endereco = null });

        Assert.True(resultado.IsValid);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public void Deve_RejeitarCidade_QuandoCidadeForVaziaOuApenasEspacos(string? cidade)
    {
        var resultado = _validator.Validate(PedidoValido() with { Cidade = cidade });

        Assert.False(resultado.IsValid);
        Assert.Contains(resultado.Errors, erro => erro.PropertyName == "Cidade");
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
}
