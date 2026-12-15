using System.Text.RegularExpressions;
using FluentValidation;

using Vivora.Api.Identity.Requests;
namespace Vivora.Api.Identity.Validators;

/// <summary>
/// Validação de entrada do cadastro de paciente (AC1 / HU-002): nome não vazio (nem apenas
/// espaços — AllowWhitespaceStrings padrão do FluentValidation), e-mail em formato válido
/// (o valor já aparado é o que se valida — a normalização trim + minúsculas é do caso de
/// uso) e senha entre 10 e 128 caracteres. Cada falha aponta para o seu campo: o campo
/// viaja no ProblemDetails (errors[].field — contrato da borda, ADR-0008 regra 4).
/// </summary>
public sealed partial class CadastroPacienteValidator : AbstractValidator<CadastroPacienteRequest>
{
    public CadastroPacienteValidator()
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
    }

    /// <summary>Formato conservador de e-mail: local @ domínio com ponto no domínio.</summary>
    [GeneratedRegex("^[^@\\s]+@[^@\\s]+\\.[^@\\s]+$", RegexOptions.Compiled)]
    private static partial Regex EmailFormato();
}
