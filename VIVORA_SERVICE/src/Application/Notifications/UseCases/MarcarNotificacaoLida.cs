using Vivora.Application.Kernel;
using Vivora.Application.Notifications.Errors;
using Vivora.Application.Notifications.Repositories;
using Vivora.Application.Notifications.Responses;
using Vivora.Domain.Kernel;

namespace Vivora.Application.Notifications.UseCases;

/// <summary>
/// Marca uma mensagem da central como lida (HU-011 AC4): só a do próprio usuário entra — a
/// inexistente ou a de outro dono devolve o mesmo 404, sem revelar existência. Relê é
/// idempotente (a primeira leitura vale, no domínio).
/// </summary>
public sealed class MarcarNotificacaoLida(
    INotificationRepository notificacaoRepository,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider)
{
    public async Task<Result<NotificacaoResumo>> ExecuteAsync(
        Guid destinatario, Guid notificacaoId, CancellationToken cancellationToken)
    {
        var notificacao = await notificacaoRepository.GetTrackedInboxByIdAsync(
            destinatario, notificacaoId, cancellationToken);
        if (notificacao is null)
            return Result<NotificacaoResumo>.Fail(NotificationsErrors.NotificacaoNaoEncontrada);

        notificacao.MarkAsRead(timeProvider.GetUtcNow());

        var commit = await unitOfWork.CommitAsync(cancellationToken);
        if (commit.IsFailure)
            return Result<NotificacaoResumo>.Fail([.. commit.Errors]);

        return Result<NotificacaoResumo>.Ok(new NotificacaoResumo(
            notificacao.Id,
            notificacao.Event,
            notificacao.Title,
            notificacao.Body,
            notificacao.ReadAt is not null,
            notificacao.ScheduledFor,
            notificacao.AppointmentId));
    }
}
