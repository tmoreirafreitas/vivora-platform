using System.Text.RegularExpressions;
using FluentValidation;

using Vivora.Api.Profiles.Requests;
namespace Vivora.Api.Profiles.Validators;

/// <summary>
/// Validação de entrada do cadastro de profissional (AC1/AC2 / HU-003): espelha o cadastro de
/// paciente (nome, e-mail, senha 10–128) e exige nome do conselho, registro e ao menos uma
/// especialidade — cadastro incompleto não se conclui e cada falha aponta o seu campo
/// (errors[].field no ProblemDetails, ADR-0008 regra 4). Se o registro tem formato válido é
/// decisão futura por conselho; nesta HU basta não vazio (sugestão da história).
/// </summary>
public sealed partial class CadastroProfissionalValidator : AbstractValidator<CadastroProfissionalRequest>
{
    public CadastroProfissionalValidator()
    {
        RuleFor(pedido => pedido.Nome)
            .NotEmpty()
            .WithMessage("Informe o nome.");

        RuleFor(pedido => pedido.Email)
            .Must(email => email is not null && EmailFormato().IsMatch(email.Trim()))
            .WithMessage("Informe um e-mail válido.");

        RuleFor(pedido => pedido.Senha)
            .NotEmpty()
            .WithMessage("Informe a senha.")
            .Length(10, 128)
            .WithMessage("A senha deve ter entre 10 e 128 caracteres.");

        RuleFor(pedido => pedido.NomeConselho)
            .NotEmpty()
            .WithMessage("Informe o nome do conselho (ex.: CRM, CRP).");

        RuleFor(pedido => pedido.RegistroConselho)
            .NotEmpty()
            .WithMessage("Informe o registro no conselho.");

        // Teto defensivo (SEG-E04): a lista vem do corpo da requisição e alimenta uma
        // consulta IN — volume absurdo é abuso, não seleção legítima do catálogo fixo.
        RuleFor(pedido => pedido.Especialidades)
            .NotEmpty()
            .WithMessage("Selecione ao menos uma especialidade.")
            .Must(especialidades => especialidades is null || especialidades.Count <= 100)
            .WithMessage("Selecione no máximo 100 especialidades.");
    }

    /// <summary>Formato conservador de e-mail: local @ domínio com ponto no domínio.</summary>
    [GeneratedRegex("^[^@\\s]+@[^@\\s]+\\.[^@\\s]+$", RegexOptions.Compiled)]
    private static partial Regex EmailFormato();
}
