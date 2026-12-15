using Vivora.Domain.Kernel;

namespace Vivora.Application.Catalog.Errors;

/// <summary>
/// Catálogo de erros tipados do módulo Catalog (ADR-0008: código estável por regra —
/// contrato com o frontend). Mensagens em pt-BR prontas para exibição.
/// </summary>
public static class CatalogErrors
{
    /// <summary>
    /// Paginação fora da faixa da Premissa V (página ≥ 1; tamanho entre 1 e 100, padrão 10):
    /// nenhuma consulta executada pelo servidor retorna volume sem limite explícito.
    /// </summary>
    public static AppError PaginacaoInvalida => new(
        ErrorClass.Validation,
        "paginacao-invalida",
        "Informe uma página a partir de 1 e um tamanho de página entre 1 e 100.");
}
