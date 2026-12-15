using Vivora.Domain.Kernel;
using FluentValidation.Results;

namespace Vivora.Api.Errors;

/// <summary>
/// Ponte FluentValidation → <see cref="Result"/> na borda (ADR-0008 regra 4): a validação de
/// entrada entra no mesmo mecanismo canônico, sem canal paralelo — cada falha de validação
/// vira um <see cref="AppError"/> de classe <see cref="ErrorClass.Validation"/> com código
/// estável, mensagem pt-BR e o campo ao qual se refere. O FluentValidation continua válidando
/// formato; a invariante do agregado permanece no domínio (regra 4).
/// </summary>
public static class ValidationBridge
{
    /// <summary>Código estável do erro de validação de campo (contrato publicado no Scalar).</summary>
    public const string FieldValidationError = "validacao-de-campo";

    /// <summary>
    /// Converte o resultado do FluentValidation em <see cref="Result"/>: sucesso → Ok;
    /// falhas → um AppError por falha ( campo quando o Failure traz o nome do campo).
    /// </summary>
    public static Result FromValidationResult(ValidationResult validationResult) =>
        validationResult.IsValid
            ? Result.Ok()
            : Result.Fail(validationResult.Errors
                .Select(failure => new AppError(
                    ErrorClass.Validation,
                    FieldValidationError,
                    failure.ErrorMessage,
                    string.IsNullOrEmpty(failure.PropertyName) ? null : failure.PropertyName))
                .ToArray());
}