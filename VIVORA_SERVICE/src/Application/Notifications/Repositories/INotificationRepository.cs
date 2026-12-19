using Vivora.Application.Kernel;
using Vivora.Domain.Notifications;

namespace Vivora.Application.Notifications.Repositories;

/// <summary>
/// Porta de notificações (ADR-0009): os casos de uso gravam a notificação na MESMA
/// transação do fato de negócio (outbox sem broker). As leituras/estados do worker de
/// e-mail vivem na porta própria do canal (IEmailNotificationWorkerRepository).
/// </summary>
public interface INotificationRepository
{
    Task AddAsync(Notification notification, CancellationToken cancellationToken);

    /// <summary>Grava o conjunto de notificações numa só operação, na mesma transação do fato.</summary>
    Task AddRangeAsync(IReadOnlyCollection<Notification> notifications, CancellationToken cancellationToken);

    /// <summary>Todas as comunicações de uma consulta, rastreadas para o caso de uso atualizar/remover.</summary>
    Task<IReadOnlyList<Notification>> ListTrackedByAppointmentAsync(
        Guid appointmentId, CancellationToken cancellationToken);

    /// <summary>Remove o conjunto na transação corrente (ex.: lembretes ainda não disparados de consulta encerrada).</summary>
    void RemoveRange(IReadOnlyCollection<Notification> notifications);

    /// <summary>
    /// Página da central do dono (HU-011 AC4): só inbox já vencidas, em ordem cronológica
    /// decrescente determinística, paginada na origem (Premissa V).
    /// </summary>
    Task<PagedList<Notification>> ListInboxPageAsync(
        Guid destinatario, DateTimeOffset agora, int pagina, int tamanhoPagina,
        CancellationToken cancellationToken);

    /// <summary>Uma mensagem da central do dono, rastreada para marcar lida; alheia devolve nula.</summary>
    Task<Notification?> GetTrackedInboxByIdAsync(
        Guid destinatario, Guid notificacaoId, CancellationToken cancellationToken);

    /// <summary>Marca como lidas todas as vencidas não lidas do dono; devolve quantas foram.</summary>
    Task<int> MarkAllAsReadAsync(Guid destinatario, DateTimeOffset agora, CancellationToken cancellationToken);
}
