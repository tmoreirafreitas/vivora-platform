namespace Vivora.Api.Profiles.Responses;

/// <summary>
/// Item da fila de validação para a borda (HU-005 AC1): cadastro pendente com os dados
/// declarados que o administrador precisa para decidir — nunca dado de outro papel além do
/// necessário à análise.
/// </summary>
public sealed record CredenciamentoPendenteResponse(
    Guid ProfissionalId,
    string Nome,
    string Email,
    string NomeConselho,
    string RegistroConselho,
    DateTimeOffset EnviadoEm,
    int TotalReenvios,
    IReadOnlyList<string> Especialidades);

/// <summary>
/// Página da fila de validação (Premissa V): itens da página + metadados de navegação
/// calculados sobre o total de pendentes, independentemente da página pedida.
/// </summary>
public sealed record PaginaCredenciamentosPendentesResponse(
    IReadOnlyList<CredenciamentoPendenteResponse> Itens,
    int Pagina,
    int TamanhoPagina,
    int TotalRegistros,
    int TotalPaginas,
    bool TemProximaPagina,
    bool TemPaginaAnterior);
