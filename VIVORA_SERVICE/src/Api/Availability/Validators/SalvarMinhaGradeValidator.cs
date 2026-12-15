using FluentValidation;
using Vivora.Api.Availability.Requests;

namespace Vivora.Api.Availability.Validators;

/// <summary>
/// Validação de entrada de salvar a grade (HU-007 AC1): duração em 1–480 (a faixa física
/// do DER §2.1), teto defensivo de 100 faixas (SEG-E04, como nas especialidades) e, por
/// faixa, dia ISO 1–7, relógios "HH:mm" válidos e fim posterior ao início. A sobreposição
/// entre faixas e o encaixe da duração na menor faixa são regras do conjunto — do caso de
/// uso, com erro tipado próprio.
/// </summary>
public sealed class SalvarMinhaGradeValidator : AbstractValidator<SalvarMinhaGradeRequest>
{
    public SalvarMinhaGradeValidator()
    {
        RuleFor(pedido => pedido.DuracaoMinutos)
            .InclusiveBetween(1, 480)
            .WithMessage("Informe uma duração entre 1 e 480 minutos.");

        RuleFor(pedido => pedido.Faixas)
            .Must(faixas => faixas is not null && faixas.Count <= 100)
            .WithMessage("Informe no máximo 100 faixas na grade.");

        RuleForEach(pedido => pedido.Faixas)
            .ChildRules(faixa =>
            {
                faixa.RuleFor(f => f.DiaSemana)
                    .InclusiveBetween(1, 7)
                    .WithMessage("Informe um dia entre 1 (segunda) e 7 (domingo).");

                faixa.RuleFor(f => f.Inicio)
                    .Must(BeValidTime)
                    .WithMessage("Informe um horário de início válido (HH:mm).");

                faixa.RuleFor(f => f.Fim)
                    .Must(BeValidTime)
                    .WithMessage("Informe um horário de fim válido (HH:mm).")
                    .Must((f, fim) => !TryParseTime(f.Inicio, out var inicio) ||
                                      !TryParseTime(fim, out var fimHora) ||
                                      fimHora > inicio)
                    .WithMessage("A faixa precisa terminar depois de começar.");
            });
    }

    internal static bool BeValidTime(string? valor) => TryParseTime(valor, out _);

    /// <summary>Relógio estrito "HH:mm" (a tela envia exatamente este formato): dois dígitos, 00–23 e 00–59.</summary>
    internal static bool TryParseTime(string? valor, out TimeOnly hora)
    {
        hora = default;
        if (valor is null || valor.Length != 5 || valor[2] != ':' ||
            !char.IsDigit(valor[0]) || !char.IsDigit(valor[1]) ||
            !char.IsDigit(valor[3]) || !char.IsDigit(valor[4]))
            return false;

        var horas = (valor[0] - '0') * 10 + (valor[1] - '0');
        var minutos = (valor[3] - '0') * 10 + (valor[4] - '0');
        if (horas > 23 || minutos > 59)
            return false;

        hora = new TimeOnly(horas, minutos);
        return true;
    }
}
