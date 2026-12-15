using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Vivora.Application.Kernel;
using Vivora.Domain.Kernel;

namespace Vivora.Api.Errors;

/// <summary>
/// Handler do <c>UseExceptionHandler()</c> para as exceções conhecidas do limite
/// (ADR-0008 regra 7; Premissas VI e X [B]): a base (a) de falha técnica —
/// persistência, conexão, SMTP, timeout — e a base (b) de violação de invariante
/// por erro de programação viram ProblemDetails 500 **sem pilha, sem detalhe
/// interno e sem dado sensível**, escritos pelo <c>ProblemDetails</c> do framework
/// via <c>Results.Problem</c>, com a exceção real no log estruturado (com a
/// correlação da requisição). As demais exceções não são tratadas aqui e seguem
/// para o comportamento padrão do framework: em produção o fallback do
/// <c>UseExceptionHandler</c> escreve o mesmo ProblemDetails genérico (normalizado
/// pela customização do <c>AddProblemDetails</c>); em Development aparece a
/// developer exception page. Condições previsíveis de negócio nunca chegam aqui —
/// são <see cref="Vivora.Domain.Kernel.Result"/>, convertidas pelo conversor único
/// na borda.
/// </summary>
public sealed class TechnicalFailureHandler(ILogger<TechnicalFailureHandler> logger) : IExceptionHandler
{
    public const string GenericType = "falha-interna";
    public const string GenericTitle = "Falha técnica";
    public const string GenericDetail = "Ocorreu um erro interno. Tente novamente mais tarde.";

    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        // Fora das duas bases conhecidas, quem responde é o padrão do framework
        // (fallback em ProblemDetails genérico em produção; developer exception
        // page em Development) — inclusive o transporte do pipeline, como o
        // BadHttpRequest de status do cliente e o cancelamento do cliente.
        if (exception is not (TechnicalFailureException or InvariantViolationException)
            || httpContext.Response.HasStarted)
        {
            return false;
        }

        // Log estruturado com o tipo e a mensagem internos — nunca credencial, token ou
        // dado pessoal (Premissa VI); a resposta ao cliente é o genérico abaixo.
        logger.LogError(
            exception,
            "Falha técnica tratada no limite: {ExceptionType} em {Method} {Path}",
            exception.GetType().Name,
            httpContext.Request.Method,
            httpContext.Request.Path);

        var problem = new ProblemDetails
        {
            Type = GenericType,
            Title = GenericTitle,
            Status = StatusCodes.Status500InternalServerError,
            Detail = GenericDetail,
        };
        problem.Extensions["errors"] = Array.Empty<ProblemError>();

        // O ProblemDetails do framework (registrado por AddProblemDetails) escreve
        // o corpo — application/problem+json por conta dele, sem serialização à mão.
        await Results.Problem(problem).ExecuteAsync(httpContext);
        return true;
    }
}
