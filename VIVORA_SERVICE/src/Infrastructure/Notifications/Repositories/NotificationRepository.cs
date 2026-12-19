using Microsoft.EntityFrameworkCore;
using Vivora.Application.Kernel;
using Vivora.Application.Notifications.Repositories;
using Vivora.Domain.Notifications;
using Vivora.Infrastructure.Persistence;

namespace Vivora.Infrastructure.Notifications.Repositories;

/// <summary>
/// Acesso de persistência a notifications (DER §4.1): escrita simples com change tracking — a linha é
/// gravada pelo IUnitOfWork na mesma transação do fato de negócio (ADR-0009 item 1).
/// </summary>
internal sealed class NotificationRepository(VivoraDbContext context) : INotificationRepository
{
    public Task AddAsync(Notification notification, CancellationToken cancellationToken) =>
        context.Set<Notification>().AddAsync(notification, cancellationToken).AsTask();

    // Rastreado de propósito: o caso de uso decide e o unit of work grava na mesma transação.
    // O volume é o das comunicações de UMA consulta (dezenas no máximo) — nunca a tabela inteira.
    public async Task<IReadOnlyList<Notification>> ListTrackedByAppointmentAsync(
        Guid appointmentId, CancellationToken cancellationToken) =>
        await context.Set<Notification>()
            .Where(n => n.AppointmentId == appointmentId)
            .ToListAsync(cancellationToken);

    public Task AddRangeAsync(IReadOnlyCollection<Notification> notifications, CancellationToken cancellationToken) =>
        context.Set<Notification>().AddRangeAsync(notifications, cancellationToken);

    public void RemoveRange(IReadOnlyCollection<Notification> notifications) =>
        context.Set<Notification>().RemoveRange(notifications);

    // Central (HU-011 AC4): leitura sem rastreio, só inbox vencida do dono; a ordem é o
    // instante em que a mensagem vale para ele (vencimento), com desempates determinísticos.
    // O índice ix_notifications_recipient_created sustenta o filtro por destinatário.
    public Task<PagedList<Notification>> ListInboxPageAsync(
        Guid destinatario, DateTimeOffset agora, int pagina, int tamanhoPagina,
        CancellationToken cancellationToken) =>
        context.Set<Notification>()
            .AsNoTracking()
            .Where(n => n.RecipientUserId == destinatario
                && n.Channel == Notification.Channels.Inbox
                && n.ScheduledFor <= agora)
            .OrderByDescending(n => n.ScheduledFor)
            .ThenByDescending(n => n.CreatedAt)
            .ThenByDescending(n => n.Id)
            .ToPagedListAsync(pagina, tamanhoPagina, cancellationToken);

    public Task<Notification?> GetTrackedInboxByIdAsync(
        Guid destinatario, Guid notificacaoId, CancellationToken cancellationToken) =>
        context.Set<Notification>()
            .FirstOrDefaultAsync(
                n => n.Id == notificacaoId
                    && n.RecipientUserId == destinatario
                    && n.Channel == Notification.Channels.Inbox,
                cancellationToken);

    // Um só comando sobre o conjunto do dono (Premissa V: nada de carregar para somar em memória).
    public Task<int> MarkAllAsReadAsync(
        Guid destinatario, DateTimeOffset agora, CancellationToken cancellationToken) =>
        context.Set<Notification>()
            .Where(n => n.RecipientUserId == destinatario
                && n.Channel == Notification.Channels.Inbox
                && n.ScheduledFor <= agora
                && n.ReadAt == null)
            .ExecuteUpdateAsync(
                s => s.SetProperty(n => n.ReadAt, agora)
                    .SetProperty(n => n.UpdatedAt, agora),
                cancellationToken);
}
