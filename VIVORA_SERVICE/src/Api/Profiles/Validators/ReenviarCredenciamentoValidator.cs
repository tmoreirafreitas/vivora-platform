using FluentValidation;
using Vivora.Api.Profiles.Requests;

namespace Vivora.Api.Profiles.Validators;

/// <summary>
/// Validação de entrada do reenvio (HU-005 AC4): conselho e registro corrigidos são
/// obrigatórios — nem vazios nem só espaços — espelhando a régua do cadastro original.
/// </summary>
public sealed class ReenviarCredenciamentoValidator : AbstractValidator<ReenviarCredenciamentoRequest>
{
    public ReenviarCredenciamentoValidator()
    {
        RuleFor(pedido => pedido.NomeConselho)
            .NotEmpty()
            .WithMessage("Informe o nome do conselho.");

        RuleFor(pedido => pedido.RegistroConselho)
            .NotEmpty()
            .WithMessage("Informe o registro no conselho.");
    }
}
