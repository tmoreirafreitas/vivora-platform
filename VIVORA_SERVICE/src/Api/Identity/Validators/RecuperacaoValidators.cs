using System.Text.RegularExpressions;
using FluentValidation;

using Vivora.Api.Identity.Requests;
namespace Vivora.Api.Identity.Validators;

/// <summary>
/// Validação de entrada da recuperação de acesso (AC5): e-mail em formato conservador
/// (mesma régua do cadastro/login — a normalização é do caso de uso). A resposta da
/// solicitação é genérica de qualquer forma (SEG-A11); a validação só barra lixo de forma.
/// </summary>
public sealed partial class RecuperacaoValidator : AbstractValidator<RecuperacaoRequest>
{
    public RecuperacaoValidator()
    {
        RuleFor(pedido => pedido.Email)
            .Must(email => email is not null && EmailFormato().IsMatch(email.Trim()))
            .WithMessage("Informe um e-mail válido.");
    }

    /// <summary>Formato conservador de e-mail: local @ domínio com ponto no domínio.</summary>
    [GeneratedRegex("^[^@\\s]+@[^@\\s]+\\.[^@\\s]+$", RegexOptions.Compiled)]
    private static partial Regex EmailFormato();
}

/// <summary>
/// Validação de entrada da redefinição de senha (AC5): e-mail em formato conservador
/// (partition do portão SEG-A12), token não vazio e senha na régua SEG-A16 (10–128). A
/// igualdade com a senha atual (SEG-A14) é regra de negócio do caso de uso — a borda não
/// vê hash nenhum.
/// </summary>
public sealed partial class RedefinicaoValidator : AbstractValidator<RedefinicaoRequest>
{
    public RedefinicaoValidator()
    {
        RuleFor(pedido => pedido.Email)
            .Must(email => email is not null && EmailFormatoRedefinicao().IsMatch(email.Trim()))
            .WithMessage("Informe um e-mail válido.");

        RuleFor(pedido => pedido.Token)
            .NotEmpty()
            .WithMessage("Informe o token de recuperação.");

        RuleFor(pedido => pedido.Senha)
            .NotEmpty()
            .WithMessage("Informe a senha.")
            .Length(10, 128)
            .WithMessage("A senha deve ter entre 10 e 128 caracteres.");
    }

    /// <summary>Formato conservador de e-mail: local @ domínio com ponto no domínio.</summary>
    [GeneratedRegex("^[^@\\s]+@[^@\\s]+\\.[^@\\s]+$", RegexOptions.Compiled)]
    private static partial Regex EmailFormatoRedefinicao();
}
