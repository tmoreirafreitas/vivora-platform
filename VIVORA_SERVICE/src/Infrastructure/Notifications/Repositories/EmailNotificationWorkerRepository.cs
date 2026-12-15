using Vivora.Application.Kernel;
using Microsoft.EntityFrameworkCore;
using Vivora.Application.Identity.Security;
using Vivora.Application.Notifications.Repositories;
using Vivora.Domain.Identity;
using Vivora.Domain.Notifications;
using Vivora.Infrastructure.Persistence;

namespace Vivora.Infrastructure.Notifications.Repositories;

/// <summary>
/// Acesso de persistência à fila do worker de e-mail (ADR-0009 item 4): a leitura cai direto no índice
/// parcial ix_notifications_pending, ordenada por vencimento, paginada como lote limitado
/// (Premissa V). Só `pending` entra na fila — `failed` é terminal (teto atingido, próxima
/// tentativa nula): relê-lo a cada tick contaria tentativas sem limite. A capacidade do link já vive no payload da
/// própria notificação (outbox) — aqui só se verifica que o token correspondente segue
/// aberto e vivo (hash na tabela própria, ADR-0007 item 6 — o mesmo hash do verificador de
/// redefinição, derivado pelo gerador) e se resolve o endereço real do destinatário na
/// hora do envio.
/// </summary>
internal sealed class EmailNotificationWorkerRepository(
    VivoraDbContext context,
    IPasswordResetTokenGenerator passwordResetTokenGenerator) : IEmailNotificationWorkerRepository
{
    // Tracking de propósito: o caso de uso grava a transição de estado de cada item
    // e o unit of work consolida tentativa a tentativa. Paginação/guarda e count
    // adiado (sem COUNT quando o lote esgota a fila): PagedQueryExtensions.
    public Task<PagedList<Notification>> GetPendentesVencidasAsync(
        Guid? destinatario, DateTimeOffset agora, int pageNumber, int pageSize, CancellationToken cancellationToken) =>
        context.Set<Notification>()
            .Where(n => n.Channel == Notification.Channels.Email)
            .Where(n => n.DeliveryStatus == Notification.DeliveryStatuses.Pending)
            .Where(n => destinatario == null || n.RecipientUserId == destinatario)
            .Where(n => n.ScheduledFor <= agora)
            .Where(n => n.NextAttemptAt == null || n.NextAttemptAt <= agora)
            .OrderBy(n => n.ScheduledFor)
            .ThenBy(n => n.NextAttemptAt)
            .ThenBy(n => n.Id)
            .ToPagedListAsync(pageNumber, pageSize, cancellationToken);

    public Task<bool> HasOpenTokenAsync(
        Guid notificationId, string tokenValue, DateTimeOffset agora, CancellationToken cancellationToken)
    {
        // A capacidade do payload aponta para o hash do token do MESMO usuário da
        // notificação: aberto (não consumido) e vivo agora.
        var tokenHash = passwordResetTokenGenerator.Hash(tokenValue);
        return context.Set<Notification>()
            .Where(n => n.Id == notificationId)
            .Join(
                context.Set<PasswordResetToken>(),
                n => n.RecipientUserId,
                t => t.UserId,
                (n, t) => new { n, t })
            .AnyAsync(x =>
                x.t.TokenHash == tokenHash &&
                x.t.UsedAt == null &&
                x.t.ExpiresAt > agora,
                cancellationToken);
    }

    public Task<string?> GetUserEmailAsync(Guid userId, CancellationToken cancellationToken) =>
        context.Set<User>()
            .AsNoTracking()
            .Where(u => u.Id == userId)
            .Select(u => u.Email)
            .FirstOrDefaultAsync(cancellationToken);
}
