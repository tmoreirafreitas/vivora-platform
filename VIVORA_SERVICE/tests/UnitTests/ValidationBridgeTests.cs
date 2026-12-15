using Vivora.Domain.Kernel;
using FluentValidation;
using FluentValidation.Results;
using Vivora.Api.Errors;

using Vivora.Api.Identity.Requests;
using Vivora.Api.Identity.Validators;
namespace Vivora.UnitTests;

/// <summary>
/// ADR-0008 regra 4: a validação de entrada entra no mesmo mecanismo canônico — o
/// FluentValidation produz um resultado de validação convertido para o mesmo `Result`
/// na borda, sem canal paralelo. Cada falha vira um AppError de classe Validation com
/// código estável, mensagem pt-BR e o campo ao qual se refere.
/// </summary>
public sealed class ValidationBridgeTests
{
    private sealed class CadastroPacienteValidator : AbstractValidator<CadastroPacienteRequest>
    {
        public CadastroPacienteValidator()
        {
            RuleFor(x => x.Email).NotEmpty().WithMessage("Informe o e-mail.");
            RuleFor(x => x.Senha).MinimumLength(10).WithMessage("A senha deve ter pelo menos 10 caracteres.");
        }
    }

    private sealed record CadastroPacienteRequest(string Email, string Senha);

    [Fact]
    public void Deve_DevolverResultOk_QuandoValidacaoPassarSemFalhas()
    {
        var validator = new CadastroPacienteValidator();
        CadastroPacienteRequest pedido = new("a@b.com", "senha-forte-10");

        var result = ValidationBridge.FromValidationResult(validator.Validate(pedido));

        Assert.True(result.IsSuccess);
        Assert.Empty(result.Errors);
    }

    [Fact]
    public void Deve_DevolverUmErroPorCampo_QuandoValidacaoReprovarVariosCampos()
    {
        var validator = new CadastroPacienteValidator();
        CadastroPacienteRequest pedido = new("", "curta");

        var result = ValidationBridge.FromValidationResult(validator.Validate(pedido));

        Assert.False(result.IsSuccess);
        Assert.Equal(2, result.Errors.Count);
        Assert.All(result.Errors, erro =>
        {
            Assert.Equal(ErrorClass.Validation, erro.Class);
            Assert.Equal(ValidationBridge.FieldValidationError, erro.Code);
            Assert.Equal(400, erro.Class.HttpStatus());
        });
        Assert.Contains(result.Errors, erro => erro.Field == "Email");
        Assert.Contains(result.Errors, erro => erro.Field == "Senha");
    }

    [Fact]
    public void Deve_DevolverErroSemCampo_QuandoFalhaDeValidacaoNaoTiverPropertyName()
    {
        // Falha de nível de validator (sem PropertyName) não inventa campo — Field fica nulo.
        var falha = new ValidationFailure(string.Empty, "Regra global violada.");

        var result = ValidationBridge.FromValidationResult(new ValidationResult([falha]));

        Assert.False(result.IsSuccess);
        Assert.Single(result.Errors);
        Assert.Null(result.Errors[0].Field);
        Assert.Equal("Regra global violada.", result.Errors[0].Message);
    }
}