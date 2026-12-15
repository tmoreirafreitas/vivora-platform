using System.Diagnostics;
using Microsoft.AspNetCore.Http;

namespace Vivora.Api.Observability;

/// <summary>
/// Correlação W3C (ADR-0010, Premissa VI [B]): a requisição sempre roda sobre uma atividade
/// de correlação da aplicação — continuando o rastro do chamador quando chega um traceparent
/// válido, ou gerando um rastro novo. O cabeçalho traceparent é sempre devolvido na resposta
/// e a requisição é registrada em uma linha estruturada com o identificador de correlação.
/// </summary>
public sealed class CorrelationMiddleware(RequestDelegate next, ILogger<CorrelationMiddleware> logger)
{
    public const string TraceparentHeader = "traceparent";
    public const string TracestateHeader = "tracestate";

    public async Task InvokeAsync(HttpContext context)
    {
        var activity = StartCorrelationActivity(context);
        try
        {
            context.Response.Headers[TraceparentHeader] = activity.Id;

            await next(context);
        }
        finally
        {
            logger.LogInformation(
                "Request {Method} {Path} completed with status {StatusCode} (traceparent {Traceparent})",
                context.Request.Method,
                context.Request.Path,
                context.Response.StatusCode,
                activity.Id);

            activity.Stop();
        }
    }

    /// <summary>
    /// Continua o rastro distribuído do chamador: com traceparent válido, a atividade carrega
    /// o trace-id recebido e o span do chamador como pai. Traceparent ausente ou malformado
    /// aninha a atividade no rastro do servidor (ou inicia um rastro novo).
    /// </summary>
    private static Activity StartCorrelationActivity(HttpContext context)
    {
        var activity = new Activity("Vivora.Api.request");

        var traceparent = context.Request.Headers[TraceparentHeader].ToString();
        var tracestate = context.Request.Headers[TracestateHeader].ToString();

        // tracestate ausente deve chegar como null: string vazia é inválida para o parser W3C
        if (ActivityContext.TryParse(
                traceparent,
                string.IsNullOrEmpty(tracestate) ? null : tracestate,
                isRemote: true,
                out var parentContext))
        {
            activity.SetParentId(parentContext.TraceId, parentContext.SpanId, parentContext.TraceFlags);
            activity.TraceStateString = parentContext.TraceState;
        }

        activity.Start();
        return activity;
    }
}
