using Vivora.Application.Kernel;
using Vivora.Domain.Notifications;

namespace Vivora.Application.Notifications.Repositories;

/// <summary>
/// Porta do WORKER de e-mail (ADR-0009 item 4): lê a fila pelo índice parcial
/// ix_notifications_pending (status `pending`/`failed`, vencida e sem tentativa futura).
/// A capacidade do link (payload do outbox) é validada contra o token real — aberto e vivo
/// — só no envio; o endereço do destinatário resolve-se na hora (nunca no snapshot).
/// </summary>
public interface IEmailNotificationWorkerRepository
{
    /// <summary>Página da fila vencida (o worker consome a primeira página como lote limitado, Premissa V), ordenada por vencimento com desempate determinístico.</summary>
    Task<PagedList<Notification>> GetPendentesVencidasAsync(
        Guid? destinatario, DateTimeOffset agora, int pageNumber, int pageSize, CancellationToken cancellationToken);

    /// <summary>O token apontado pelo payload da notificação segue aberto (não consumido) e vivo para o destinatário?</summary>
    Task<bool> HasOpenTokenAsync(
        Guid notificationId, string tokenValue, DateTimeOffset agora, CancellationToken cancellationToken);

    /// <summary>Endereço real do destinatário no momento do envio.</summary>
    Task<string?> GetUserEmailAsync(Guid userId, CancellationToken cancellationToken);
}
