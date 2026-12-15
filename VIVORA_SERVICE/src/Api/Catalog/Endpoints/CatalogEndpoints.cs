using Vivora.Api.Catalog.Responses;
using Vivora.Api.Errors;
using Vivora.Application.Catalog.UseCases;

namespace Vivora.Api.Catalog.Endpoints;

/// <summary>
/// Endpoints do catálogo (ADR-0001): finos pela regra R5 — recebem os parâmetros de consulta,
/// delegam ao caso de uso e convertem o resultado. A listagem é pública (referência do
/// produto, sem dado pessoal): o seletor do cadastro e a busca pública consomem sem sessão.
/// </summary>
public static class CatalogEndpoints
{
    public const string EspecialidadesPath = "/api/catalogo/especialidades";

    public static void MapCatalogEndpoints(this IEndpointRouteBuilder endpoints) =>
        endpoints.MapGet(EspecialidadesPath, ListarEspecialidadesAsync);

    /// <summary>
    /// Lista as especialidades ativas paginadas (Premissa V: padrão 10, máximo 100).
    /// Parâmetro fora da faixa é erro tipado de validação (paginacao-invalida, 400) — nunca
    /// uma lista sem limite servida por descuido.
    /// </summary>
    private static async Task<IResult> ListarEspecialidadesAsync(
        int? pagina,
        int? tamanhoPagina,
        ListSpecialties listar,
        CancellationToken cancellationToken)
    {
        var resultado = await listar.ExecuteAsync(
            pagina ?? 1,
            tamanhoPagina ?? ListSpecialties.DefaultPageSize,
            cancellationToken);

        var falha = ResultProblemConverter.ToFailure(resultado);
        if (falha is not null)
            return falha;

        var paginaCatalogo = resultado.Value;
        return Results.Json(new PaginaEspecialidadesResponse(
            paginaCatalogo
                .Select(especialidade => new EspecialidadeResponse(
                    especialidade.Id, especialidade.Codigo, especialidade.Nome))
                .ToList(),
            paginaCatalogo.PageNumber,
            paginaCatalogo.PageSize,
            paginaCatalogo.TotalCount,
            paginaCatalogo.TotalPages,
            paginaCatalogo.HasNextPage,
            paginaCatalogo.HasPreviousPage));
    }
}
