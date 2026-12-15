using FluentValidation;
using Vivora.Api.Clinical.Requests;
using Vivora.Domain.Clinical;

namespace Vivora.Api.Clinical.Validators;

/// <summary>
/// Validação de entrada do registro (HU-012): conteúdo obrigatório (não branco) dentro do
/// teto de 10.000 caracteres. Se a consulta é do profissional e já foi realizada, se o
/// vínculo autoriza e se o registro já existe são do caso de uso (erros tipados de
/// negócio), nunca da borda. O teto é medido sobre o texto aparado — o mesmo critério do
/// domínio.
/// </summary>
public sealed class SalvarRegistroAtendimentoValidator : AbstractValidator<SalvarRegistroAtendimentoRequest>
{
    public SalvarRegistroAtendimentoValidator()
    {
        RuleFor(pedido => pedido.Conteudo)
            .Must(conteudo => !string.IsNullOrWhiteSpace(conteudo))
            .WithMessage("Escreva o que foi avaliado, combinado e conduzido no atendimento.")
            .Must(conteudo => conteudo is null || conteudo.Trim().Length <= ClinicalNote.MaxContentLength)
            .WithMessage($"O registro pode ter no máximo {ClinicalNote.MaxContentLength} caracteres.");
    }
}
