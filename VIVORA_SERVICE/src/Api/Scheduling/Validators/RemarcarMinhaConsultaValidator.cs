using FluentValidation;
using Vivora.Api.Scheduling.Requests;

namespace Vivora.Api.Scheduling.Validators;

/// <summary>
/// Validação de entrada da remarcação (HU-010): o instante inicial é obrigatório e válido. Se
/// o instante é um horário livre do profissional da consulta e se a agenda do paciente está
/// livre são do caso de uso (erros tipados de negócio), nunca da borda.
/// </summary>
public sealed class RemarcarMinhaConsultaValidator : AbstractValidator<RemarcarMinhaConsultaRequest>
{
    public RemarcarMinhaConsultaValidator()
    {
        RuleFor(pedido => pedido.Inicio)
            .NotNull()
            .WithMessage("Informe o horário para o qual você quer remarcar.");
    }
}
