namespace Vivora.Application.Notifications.Responses;

/// <summary>
/// Uma mensagem da central como o destinatário a vê (HU-011 AC4): snapshot gravado no evento,
/// lida/não lida derivada de <c>read_at</c> e o instante em que a mensagem vence para ele — para
/// o lembrete, o momento do disparo; para os demais eventos, o do próprio ato.
/// </summary>
public sealed record NotificacaoResumo(
    Guid Id,
    string Evento,
    string Titulo,
    string? Corpo,
    bool Lida,
    DateTimeOffset Quando,
    Guid? ConsultaId);
