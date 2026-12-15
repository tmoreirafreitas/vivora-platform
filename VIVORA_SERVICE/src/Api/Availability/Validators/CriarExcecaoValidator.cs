using FluentValidation;
using Vivora.Api.Availability.Requests;
using Vivora.Domain.Availability;

namespace Vivora.Api.Availability.Validators;

/// <summary>
/// Validação de entrada de criar bloqueio (HU-007 AC2): tipo dentro da lista do DER §2.3,
/// início e fim locais presentes com fim posterior ao início, motivo com teto defensivo.
/// Período encerrado, sobreposição e conversão de fuso são do caso de uso (erros tipados).
/// </summary>
public sealed class CriarExcecaoValidator : AbstractValidator<CriarExcecaoRequest>
{
    public CriarExcecaoValidator()
    {
        RuleFor(pedido => pedido.Tipo)
            .Must(AvailabilityExceptionType.IsValid)
            .WithMessage("Informe um tipo válido: folga, feriado ou bloqueio.");

        RuleFor(pedido => pedido.InicioLocal)
            .NotNull()
            .WithMessage("Informe o início do bloqueio.");

        RuleFor(pedido => pedido.FimLocal)
            .NotNull()
            .WithMessage("Informe o fim do bloqueio.")
            .GreaterThan(pedido => pedido.InicioLocal!.Value)
            .WithMessage("O bloqueio precisa terminar depois de começar.")
            .When(pedido => pedido.InicioLocal.HasValue);

        RuleFor(pedido => pedido.Motivo)
            .MaximumLength(500)
            .WithMessage("O motivo pode ter no máximo 500 caracteres.");
    }
}
