using Vivora.Application.Notifications.Repositories;
using Vivora.Domain.Kernel;

namespace Vivora.Application.Notifications.UseCases;

/// <summary>
/// Marca todas as mensagens vencidas e não lidas da central do usuário como lidas (HU-011 AC4):
/// a operação é do conjunto, na origem (Premissa V) — o repositório a executa como um só
/// comando sobre as linhas do dono, sem carregar a coleção. Devolve quantas foram marcadas.
/// </summary>
public sealed class MarcarTodasComoLidas(
    INotificationRepository notificacaoRepository,
    TimeProvider timeProvider)
{
    public async Task<Result<int>> ExecuteAsync(
        Guid destinatario, CancellationToken cancellationToken)
    {
        var marcadas = await notificacaoRepository.MarkAllAsReadAsync(
            destinatario, timeProvider.GetUtcNow(), cancellationToken);
        return Result<int>.Ok(marcadas);
    }
}
