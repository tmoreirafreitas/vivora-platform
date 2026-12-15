namespace Vivora.Api.Availability.Responses;

/// <summary>
/// Uma faixa da grade na borda (HU-007 AC1): relógios locais formatados "HH:mm" — o fuso só
/// importa na expansão, nunca na exibição da intenção do profissional.
/// </summary>
public sealed record FaixaGradeResponse(Guid Id, int DiaSemana, string Inicio, string Fim);

/// <summary>Um bloqueio pontual na borda: instantes absolutos UTC (a tela exibe no fuso do profissional).</summary>
public sealed record ExcecaoResponse(
    Guid Id, string Tipo, DateTimeOffset Inicio, DateTimeOffset Fim, string? Motivo);

/// <summary>
/// A disponibilidade editável do dono (HU-007): duração vigente, fuso em somente leitura e
/// grade publicada — uma leitura só para a tela de configuração. Os bloqueios futuros têm
/// listagem paginada própria (Premissa V).
/// </summary>
public sealed record MinhaDisponibilidadeResponse(
    int DuracaoMinutos,
    string Fuso,
    IReadOnlyList<FaixaGradeResponse> Faixas);

/// <summary>
/// Página de bloqueios futuros do dono (Premissa V): itens da página + metadados sobre o
/// total de bloqueios que ainda não terminaram. Página vazia é resultado válido.
/// </summary>
public sealed record PaginaExcecoesResponse(
    IReadOnlyList<ExcecaoResponse> Itens,
    int Pagina,
    int TamanhoPagina,
    int TotalRegistros,
    int TotalPaginas,
    bool TemProximaPagina,
    bool TemPaginaAnterior);

/// <summary>Um horário livre público: intervalo absoluto UTC, sem dado pessoal adjacente (HU-007 AC1).</summary>
public sealed record HorarioLivreResponse(DateTimeOffset Inicio, DateTimeOffset Fim);

/// <summary>
/// Página de horários livres (Premissa V): itens da janela pedida + metadados sobre o total
/// calculado na mesma janela. Página vazia é resultado válido, nunca erro.
/// </summary>
public sealed record PaginaHorariosLivresResponse(
    IReadOnlyList<HorarioLivreResponse> Itens,
    int Pagina,
    int TamanhoPagina,
    int TotalRegistros,
    int TotalPaginas,
    bool TemProximaPagina,
    bool TemPaginaAnterior);
