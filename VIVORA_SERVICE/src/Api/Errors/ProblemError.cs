using System.Text.Json.Serialization;

namespace Vivora.Api.Errors;

/// <summary>
/// Um erro na extensão <c>errors</c> do ProblemDetails (ADR-0008 regra 6): código
/// estável, mensagem pt-BR pronta para exibição e o campo de entrada quando o erro
/// se refere a um campo. O envelope (type/title/status/detail) é o
/// <c>Microsoft.AspNetCore.Mvc.ProblemDetails</c> do framework — este record é só
/// o elemento da lista, não um corpo paralelo.
/// </summary>
/// <param name="Code">Código estável do erro (ex.: "email-duplicado").</param>
/// <param name="Message">Mensagem em pt-BR pronta para exibição.</param>
/// <param name="Field">Campo de entrada ao qual o erro se refere; omitido quando nulo.</param>
internal sealed record ProblemError(
    string Code,
    string Message,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Field = null);
