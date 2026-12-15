namespace Vivora.Api.Notifications.Responses;

/// <summary>Uma mensagem da central como o destinatário a vê (HU-011 AC4).</summary>
public sealed record NotificacaoResponse(
    Guid Id, string Evento, string Titulo, string? Corpo, bool Lida, DateTimeOffset Quando, Guid? ConsultaId);

/// <summary>Página da central com metadados de navegação (Premissa V).</summary>
public sealed record PaginaNotificacoesResponse(
    IReadOnlyList<NotificacaoResponse> Itens,
    int Pagina,
    int TamanhoPagina,
    int TotalRegistros,
    int TotalPaginas,
    bool TemProximaPagina,
    bool TemPaginaAnterior);

/// <summary>Quantas mensagens a marcação em lote alcançou.</summary>
public sealed record MarcarTodasLidasResponse(int Marcadas);
