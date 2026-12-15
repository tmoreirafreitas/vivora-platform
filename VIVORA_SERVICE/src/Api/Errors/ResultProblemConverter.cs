using System.Globalization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Vivora.Domain.Kernel;

namespace Vivora.Api.Errors;

/// <summary>
/// Conversor único de <see cref="Result"/> para ProblemDetails (RFC 9457) — ADR-0008
/// regra 6: nenhum endpoint escolhe status nem formato de erro manualmente; a classe
/// do erro traz o status fixo e este conversor monta o <c>ProblemDetails</c> do
/// framework (código estável em <c>type</c>, mensagem pt-BR em <c>detail</c>, erros
/// por campo na extensão <c>errors</c>) e o entrega ao <c>Results.Problem</c> — a
/// serialização e o media type <c>application/problem+json</c> são do framework
/// (registrado por `AddProblemDetails`), não desta borda. O contrato é publicado no
/// Scalar/OpenAPI como parte da API. O caminho de sucesso pertence ao endpoint (o
/// valor de sucesso é do caso de uso) — o conversor só trata falha.
/// </summary>
public static class ResultProblemConverter
{
    /// <summary>
    /// Converte o Result em resposta HTTP: falha → ProblemDetails; sucesso → o endpoint
    /// devolve seu próprio valor (este método não decide o formato do sucesso).
    /// </summary>
    public static IResult? ToFailure<T>(Result<T> result) =>
        result.IsFailure ? ToProblem(result.Errors) : null;

    /// <summary>Sobrecarga para Result sem valor (operações como logout): falha → ProblemDetails; sucesso → null.</summary>
    public static IResult? ToFailure(Result result) =>
        result.IsFailure ? ToProblem(result.Errors) : null;

    /// <summary>Converte a coleção de erros de negócio em ProblemDetails do framework.</summary>
    public static IResult ToProblem(IReadOnlyList<AppError> errors)
    {
        // O status é da classe do erro principal — a tabela do ADR-0008 é a única fonte.
        var primary = errors[0];
        var problem = new ProblemDetails
        {
            Type = primary.Code,
            Title = TitleOf(primary.Class),
            Status = primary.Class.HttpStatus(),
            Detail = primary.Message,
        };
        problem.Extensions["errors"] = errors
            .Select(error => new ProblemError(error.Code, error.Message, error.Field))
            .ToList();

        IResult problemResult = Results.Problem(problem);

        // Throttled (SEG-A12) também traz Retry-After — o header é parte do contrato 429.
        return primary.RetryAfterSeconds is int espera
            ? new ThrottledProblemResponse(problemResult, espera)
            : problemResult;
    }

    /// <summary>
    /// IResult mínimo para o 429 tipado — existe só porque o header Retry-After do
    /// Throttled (SEG-A12) precisa ser escrito antes do corpo; o corpo continua sendo
    /// o <c>Results.Problem</c> do framework. O nome evita "Result" de propósito: o
    /// teste de arquitetura do ADR-0008 reserva esse sufixo para tipos de resultado
    /// de caso de uso, e isto é transporte HTTP.
    /// </summary>
    private sealed class ThrottledProblemResponse(IResult problemResult, int retryAfterSeconds) : IResult
    {
        public async Task ExecuteAsync(HttpContext httpContext)
        {
            httpContext.Response.Headers.RetryAfter =
                retryAfterSeconds.ToString(CultureInfo.InvariantCulture);
            await problemResult.ExecuteAsync(httpContext);
        }
    }

    private static string TitleOf(ErrorClass errorClass) => errorClass switch
    {
        ErrorClass.Validation => "Erro de validação",
        ErrorClass.BusinessRule => "Regra de negócio não atendida",
        ErrorClass.Conflict => "Conflito de estado",
        ErrorClass.NotFound => "Recurso inexistente",
        ErrorClass.Unauthenticated => "Não autenticado",
        ErrorClass.Forbidden => "Sem permissão para o recurso",
        ErrorClass.Throttled => "Muitas tentativas",
        _ => "Erro",
    };
}
