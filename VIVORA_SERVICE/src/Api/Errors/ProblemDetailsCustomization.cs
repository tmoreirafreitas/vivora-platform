using Microsoft.AspNetCore.Http;

namespace Vivora.Api.Errors;

/// <summary>
/// Customização dos problemas que o framework escreve sozinho — respostas de erro
/// sem corpo do pipeline (<c>UseStatusCodePages</c>: 401/403/404/405/429 de
/// transporte) e o fallback do <c>UseExceptionHandler</c> — registrada em
/// <c>AddProblemDetails</c>. Só completa o envelope do contrato (ADR-0008 regra 6)
/// onde o automático nasce incompleto: <c>errors</c> vazio, <c>detail</c> genérico
/// pt-BR sem vazar o recurso negado (SEG-Z14) e o 500 genérico; problemas já
/// montados pelo conversor único (<c>ResultProblemConverter</c>) passam intactos.
/// </summary>
internal static class ProblemDetailsCustomization
{
    public static void Customize(ProblemDetailsContext context)
    {
        var problem = context.ProblemDetails;

        // O serviço padrão injeta "traceId" em todo problema escrito por ele — o
        // envelope da Api é fechado (ADR-0008), a correlação já viaja no header
        // traceparent (ADR-0010) e respostas anti-enumeração não podem diferir
        // por requisição (SEG-A11).
        problem.Extensions.Remove("traceId");

        if (!problem.Extensions.ContainsKey("errors"))
            problem.Extensions["errors"] = Array.Empty<ProblemError>();

        // Nem todo status automático tem type no mapa padrão do framework (o 429 do
        // limitador nascia sem ele) — o RFC 9457 reserva "about:blank" para isso.
        if (string.IsNullOrWhiteSpace(problem.Type))
            problem.Type = "about:blank";

        if (problem.Status == StatusCodes.Status500InternalServerError
            && (string.IsNullOrWhiteSpace(problem.Detail) || context.Exception is not null))
        {
            problem.Type = TechnicalFailureHandler.GenericType;
            problem.Title = TechnicalFailureHandler.GenericTitle;
            problem.Detail = TechnicalFailureHandler.GenericDetail;
            return;
        }

        if (string.IsNullOrWhiteSpace(problem.Detail))
            problem.Detail = DetailFor(problem.Status, problem.Title);
    }

    private static string DetailFor(int? status, string? title) => status switch
    {
        StatusCodes.Status400BadRequest => "A requisição é inválida.",
        StatusCodes.Status401Unauthorized => "Não autenticado.",
        StatusCodes.Status403Forbidden => "Sem permissão para o recurso.",
        StatusCodes.Status404NotFound => "Recurso inexistente.",
        StatusCodes.Status405MethodNotAllowed => "Método não permitido para este recurso.",
        StatusCodes.Status429TooManyRequests => "Muitas tentativas. Aguarde e tente novamente.",
        _ => title ?? "Erro.",
    };
}
