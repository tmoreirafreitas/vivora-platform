using Vivora.Api.Profiles.Requests;
using Vivora.Api.Profiles.Validators;

namespace Vivora.UnitTests;

/// <summary>
/// HU-005 AC3/AC4: a validação na borda do reenvio — o profissional corrige conselho e
/// registro antes de reenviar, e os dois continuam obrigatórios (nem vazios nem só
/// espaços), com a mesma régua do cadastro original.
/// </summary>
public sealed class ReenviarCredenciamentoValidatorTests
{
    private readonly ReenviarCredenciamentoValidator _validator = new();

    private static ReenviarCredenciamentoRequest PedidoValido() => new("CRM-MS", "654321-MS");

    [Fact]
    public void Deve_AceitarPedido_QuandoConselhoERegistroInformados()
    {
        var resultado = _validator.Validate(PedidoValido());

        Assert.True(resultado.IsValid);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public void Deve_RejeitarConselho_QuandoVazioOuApenasEspacos(string? nomeConselho)
    {
        var resultado = _validator.Validate(PedidoValido() with { NomeConselho = nomeConselho });

        Assert.False(resultado.IsValid);
        Assert.Contains(resultado.Errors, erro => erro.PropertyName == "NomeConselho");
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public void Deve_RejeitarRegistro_QuandoVazioOuApenasEspacos(string? registroConselho)
    {
        var resultado = _validator.Validate(PedidoValido() with { RegistroConselho = registroConselho });

        Assert.False(resultado.IsValid);
        Assert.Contains(resultado.Errors, erro => erro.PropertyName == "RegistroConselho");
    }
}
