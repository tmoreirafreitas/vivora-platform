using FluentValidation;
using Vivora.Api.Clinical.Requests;
using Vivora.Domain.Clinical;

namespace Vivora.Api.Clinical.Validators;

/// <summary>
/// Validação de entrada do pedido de exames (HU-014): exames obrigatórios (não brancos) até
/// 2.000 caracteres e instruções opcionais até 4.000, medidos sobre o texto aparado — o
/// mesmo critério do domínio. Vínculo e autoria são do caso de uso, nunca da borda.
/// </summary>
public sealed class SalvarPedidoExamesValidator : AbstractValidator<SalvarPedidoExamesRequest>
{
    public SalvarPedidoExamesValidator()
    {
        RuleFor(pedido => pedido.Exames)
            .Must(ExamRequest.IsValidExams)
            .WithMessage($"Informe os exames pedidos com até {ExamRequest.MaxExamsLength} caracteres.");

        RuleFor(pedido => pedido.Instrucoes)
            .Must(ExamRequest.IsValidInstructions)
            .WithMessage($"As instruções podem ter no máximo {ExamRequest.MaxInstructionsLength} caracteres.");
    }
}
