using FluentValidation;
using Vivora.Api.Profiles.Requests;

namespace Vivora.Api.Profiles.Validators;

/// <summary>
/// Validação de entrada de salvar o próprio perfil (HU-004 AC1): cidade obrigatória (não
/// vazia nem só espaços — a mesma régua do cadastro para "não branco") e ao menos uma
/// especialidade, com o teto defensivo de 100 (SEG-E04, como no cadastro). Região e
/// endereço são opcionais; existência/vigência das especialidades é do caso de uso.
/// </summary>
public sealed class SalvarMeuPerfilValidator : AbstractValidator<SalvarMeuPerfilRequest>
{
    public SalvarMeuPerfilValidator()
    {
        RuleFor(pedido => pedido.Cidade)
            .NotEmpty()
            .WithMessage("Informe a cidade do local de atendimento.");

        RuleFor(pedido => pedido.Especialidades)
            .NotEmpty()
            .WithMessage("Selecione ao menos uma especialidade.")
            .Must(especialidades => especialidades is null || especialidades.Count <= 100)
            .WithMessage("Selecione no máximo 100 especialidades.");
    }
}
