using Vivora.Application.Clinical.Errors;
using Vivora.Domain.Clinical;
using Vivora.Domain.Kernel;

namespace Vivora.Application.Clinical.Policies;

/// <summary>
/// Limites dos textos do pedido de exames (HU-014) como erros tipados por campo: exames
/// obrigatórios até 2.000 e instruções opcionais até 4.000 caracteres, medidos sobre o texto
/// aparado — o mesmo critério do domínio, que só é chamado com textos já aprovados aqui.
/// </summary>
public static class PedidoExamesTextosPolicy
{
    /// <summary>Os erros de campo do pedido; vazio quando os dois textos estão nos limites.</summary>
    public static IReadOnlyList<AppError> Validar(string? exams, string? instructions)
    {
        var erros = new List<AppError>(2);
        if (!ExamRequest.IsValidExams(exams))
            erros.Add(ClinicalErrors.ExamesInvalidos);
        if (!ExamRequest.IsValidInstructions(instructions))
            erros.Add(ClinicalErrors.InstrucoesInvalidas);
        return erros;
    }
}
