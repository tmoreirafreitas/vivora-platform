namespace Vivora.Api.Catalog.Responses;

/// <summary>
/// Especialidade do catálogo para a borda (HU-003): id opaco, código estável e nome de
/// exibição — o seletor do cadastro consome exatamente isto.
/// </summary>
public sealed record EspecialidadeResponse(Guid Id, string Codigo, string Nome);

/// <summary>
/// Página do catálogo (Premissa V): itens da página + metadados de navegação calculados sobre
/// o total com os mesmos filtros (só ativas), independentemente da página pedida.
/// </summary>
public sealed record PaginaEspecialidadesResponse(
    IReadOnlyList<EspecialidadeResponse> Itens,
    int Pagina,
    int TamanhoPagina,
    int TotalRegistros,
    int TotalPaginas,
    bool TemProximaPagina,
    bool TemPaginaAnterior);
