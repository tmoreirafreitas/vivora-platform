using System.Text.RegularExpressions;
using FluentValidation;

using Vivora.Api.Identity.Requests;
namespace Vivora.Api.Identity.Validators;

/// <summary>
/// Validação de entrada do login (AC3/AC4): e-mail em formato válido (o mesmo formato
/// conservador do cadastro — o valor já aparado é o que se valida) e senha não vazia.
/// Sem régua de tamanho da senha de propósito: o login não reexpõe a política do cadastro
/// (contas criadas antes de um ajuste de política continuam entrando). Cada falha aponta
/// para o seu campo no ProblemDetails (errors[].field — contrato da borda, ADR-0008 regra 4).
/// </summary>
public sealed partial class LoginValidator : AbstractValidator<LoginRequest>
{
    public LoginValidator()
    {
        RuleFor(pedido => pedido.Email)
            .Must(email => email is not null && EmailFormato().IsMatch(email.Trim()))
            .WithMessage("Informe um e-mail válido.");

        RuleFor(pedido => pedido.Senha)
            .NotEmpty()
            .WithMessage("Informe a senha.");
    }

    /// <summary>Formato conservador de e-mail: local @ domínio com ponto no domínio.</summary>
    [GeneratedRegex("^[^@\\s]+@[^@\\s]+\\.[^@\\s]+$", RegexOptions.Compiled)]
    private static partial Regex EmailFormato();
}
