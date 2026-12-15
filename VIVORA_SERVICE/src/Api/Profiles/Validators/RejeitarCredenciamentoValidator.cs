using FluentValidation;
using Vivora.Api.Profiles.Requests;
using Vivora.Domain.Profiles;

namespace Vivora.Api.Profiles.Validators;

/// <summary>
/// Validação de entrada da rejeição (HU-005 AC3): motivo obrigatório — nem vazio nem só
/// espaços — e dentro do teto que a análise aceita. O teto é o do domínio
/// (<see cref="CredentialingReview.MaxReasonLength"/>): borda e fábrica nunca divergem.
/// </summary>
public sealed class RejeitarCredenciamentoValidator : AbstractValidator<RejeitarCredenciamentoRequest>
{
    public RejeitarCredenciamentoValidator()
    {
        RuleFor(pedido => pedido.Motivo)
            .NotEmpty()
            .WithMessage("Informe o motivo da rejeição para o profissional corrigir os dados.")
            .MaximumLength(CredentialingReview.MaxReasonLength)
            .WithMessage($"O motivo deve ter no máximo {CredentialingReview.MaxReasonLength} caracteres.");
    }
}
