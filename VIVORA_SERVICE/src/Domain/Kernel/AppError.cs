namespace Vivora.Domain.Kernel;

/// <summary>
/// Classe do erro de negócio (ADR-0008 regra 6): determina o status HTTP fixo da resposta
/// — a borda converte, nenhum endpoint escolhe status manualmente. A tabela é contrato:
/// validação 400, regra de negócio 422, conflito 409, inexistente 404, não autenticado 401,
/// sem direito 403. Falha técnica (500 genérico) não é um <see cref="AppError"/> — é exceção
/// de base (a), tratada no limite da Api (handler único do framework).
/// </summary>
public enum ErrorClass
{
    /// <summary>Entrada inválida em campo(s) — HTTP 400.</summary>
    Validation = 0,

    /// <summary>Regra de negócio não atendida ou comando inconsistente — HTTP 422.</summary>
    BusinessRule = 1,

    /// <summary>Conflito de estado ou de concorrência (e-mail já em uso) — HTTP 409.</summary>
    Conflict = 2,

    /// <summary>Recurso inexistente — HTTP 404.</summary>
    NotFound = 3,

    /// <summary>Não autenticado — HTTP 401.</summary>
    Unauthenticated = 4,

    /// <summary>Autenticado sem direito (papel, dono, vínculo, titular) — HTTP 403.</summary>
    Forbidden = 5,

    /// <summary>
    /// Excesso de tentativas (SEG-A12) — HTTP 429. Diferente do rejection do limitador de
    /// IP (transporte, sem corpo): aqui a regra de contagem de falhas é de aplicação e o
    /// erro é tipado no contrato (código estável + Retry-After em segundos).
    /// </summary>
    Throttled = 6,
}

/// <summary>
/// Mapeia cada classe de erro para o status HTTP fixado na tabela do ADR-0008 regra 6.
/// O conversor único da borda consome este valor — é a única fonte do status.
/// </summary>
public static class ErrorClassExtensions
{
    public static int HttpStatus(this ErrorClass errorClass) => errorClass switch
    {
        ErrorClass.Validation => 400,
        ErrorClass.BusinessRule => 422,
        ErrorClass.Conflict => 409,
        ErrorClass.NotFound => 404,
        ErrorClass.Unauthenticated => 401,
        ErrorClass.Forbidden => 403,
        ErrorClass.Throttled => 429,
        _ => 500,
    };
}

/// <summary>
/// Erro tipado do sistema (ADR-0008): código estável por regra (contrato com o frontend e
/// changelog de API), mensagem em pt-BR pronta para exibição e, quando o erro se refere a um
/// campo de entrada, o nome do campo. O catálogo de códigos é mantido aqui — código novo sem
/// registro no contrato deixa o cliente sem tratamento.
/// </summary>
/// <param name="Class">Classe do erro — determina o status HTTP na borda.</param>
/// <param name="Code">Código estável do erro (ex.: "email-duplicado").</param>
/// <param name="Message">Mensagem em pt-BR pronta para exibição ao usuário.</param>
/// <param name="Field">Campo de entrada ao qual o erro se refere; nulo quando não se aplica.</param>
/// <param name="RetryAfterSeconds">Quando o erro é <see cref="ErrorClass.Throttled"/>,
/// quantos segundos o cliente deve esperar antes de tentar de novo (header Retry-After);
/// nulo para as demais classes.</param>
public sealed record AppError(
    ErrorClass Class,
    string Code,
    string Message,
    string? Field = null,
    int? RetryAfterSeconds = null);