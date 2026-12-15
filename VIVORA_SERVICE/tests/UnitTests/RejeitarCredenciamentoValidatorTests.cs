using Vivora.Api.Profiles.Requests;
using Vivora.Api.Profiles.Validators;
using Vivora.Domain.Profiles;

namespace Vivora.UnitTests;

/// <summary>
/// HU-005 AC3: a validação na borda da rejeição — o motivo é obrigatório (nem vazio nem só
/// espaços) e respeita o teto do domínio; sem motivo o profissional não saberia o que
/// corrigir, e é o banco (CHECK) quem barra o deslize se a borda falhar.
/// </summary>
public sealed class RejeitarCredenciamentoValidatorTests
{
    private readonly RejeitarCredenciamentoValidator _validator = new();

    [Fact]
    public void Deve_AceitarMotivo_QuandoInformadoDentroDoLimite()
    {
        var resultado = _validator.Validate(new RejeitarCredenciamentoRequest("Registro ilegível."));

        Assert.True(resultado.IsValid);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public void Deve_RejeitarMotivo_QuandoVazioOuApenasEspacos(string? motivo)
    {
        var resultado = _validator.Validate(new RejeitarCredenciamentoRequest(motivo));

        Assert.False(resultado.IsValid);
        Assert.Contains(resultado.Errors, erro => erro.PropertyName == "Motivo");
    }

    [Fact]
    public void Deve_RejeitarMotivo_QuandoExcedeOLimiteDoDominio()
    {
        var motivoLongo = new string('a', CredentialingReview.MaxReasonLength + 1);

        var resultado = _validator.Validate(new RejeitarCredenciamentoRequest(motivoLongo));

        Assert.False(resultado.IsValid);
        Assert.Contains(resultado.Errors, erro => erro.PropertyName == "Motivo");
    }
}
