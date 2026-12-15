using FluentValidation;
using Vivora.Api.Scheduling.Requests;

namespace Vivora.Api.Scheduling.Validators;

/// <summary>
/// Validação de entrada do agendamento (HU-008): o instante inicial é obrigatório e válido.
/// Se o instante é um horário livre, se o profissional está publicado e se a agenda do paciente
/// está livre são do caso de uso (erros tipados de negócio), nunca da borda.
/// </summary>
public sealed class AgendarConsultaValidator : AbstractValidator<AgendarConsultaRequest>
{
    public AgendarConsultaValidator()
    {
        RuleFor(pedido => pedido.Inicio)
            .NotNull()
            .WithMessage("Informe o horário que você quer agendar.");
    }
}
