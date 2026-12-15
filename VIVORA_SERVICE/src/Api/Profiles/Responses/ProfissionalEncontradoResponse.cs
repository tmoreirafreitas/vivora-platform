namespace Vivora.Api.Profiles.Responses;

/// <summary>
/// Resultado da busca pública para a borda (HU-006 AC1): profissional publicado com
/// nome, especialidades e local único — o mínimo público do perfil (HU-004), mais o
/// identificador que liga à página pública. Nenhum dado pessoal ou clínico sai aqui.
/// </summary>
public sealed record ProfissionalEncontradoResponse(
    Guid ProfissionalId,
    string Nome,
    IReadOnlyList<EspecialidadeVinculadaResponse> Especialidades,
    LocalAtendimentoResponse Local);

/// <summary>
/// Página de resultados da busca (Premissa V): itens da página + metadados de navegação
/// calculados sobre o total que atende aos filtros, independentemente da página pedida.
/// Página vazia é resultado válido (AC6) — lista vazia com total zero, nunca erro.
/// </summary>
public sealed record PaginaProfissionaisEncontradosResponse(
    IReadOnlyList<ProfissionalEncontradoResponse> Itens,
    int Pagina,
    int TamanhoPagina,
    int TotalRegistros,
    int TotalPaginas,
    bool TemProximaPagina,
    bool TemPaginaAnterior);
