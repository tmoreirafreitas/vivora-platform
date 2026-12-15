using Vivora.Application.Kernel;
using Vivora.Application.Notifications.Errors;
using Vivora.Application.Notifications.Repositories;
using Vivora.Application.Notifications.Responses;
using Vivora.Domain.Kernel;

namespace Vivora.Application.Notifications.UseCases;

/// <summary>
/// Central de notificações do próprio usuário (HU-011 AC4): só as mensagens de inbox já
/// vencidas — o lembrete pré-criado só aparece quando vence e a linha de e-mail nunca é
/// mensagem da central — em ordem cronológica decrescente (mais recentes primeiro), paginadas
/// na origem (Premissa V). O dono vem sempre da sessão, nunca da requisição.
/// </summary>
public sealed class ListarNotificacoes(
    INotificationRepository notificacaoRepository,
    TimeProvider timeProvider)
{
    /// <summary>Tamanho padrão da Premissa V quando a borda não informa.</summary>
    public const int DefaultPageSize = 10;

    /// <summary>Teto da Premissa V: nenhum volume sem limite explícito.</summary>
    public const int MaxPageSize = 100;

    public async Task<Result<PagedList<NotificacaoResumo>>> ExecuteAsync(
        Guid destinatario, int pagina, int tamanhoPagina, CancellationToken cancellationToken)
    {
        if (pagina < 1 || tamanhoPagina < 1 || tamanhoPagina > MaxPageSize)
            return Result<PagedList<NotificacaoResumo>>.Fail(NotificationsErrors.PaginacaoInvalida);

        var paginaNotificacoes = await notificacaoRepository.ListInboxPageAsync(
            destinatario, timeProvider.GetUtcNow(), pagina, tamanhoPagina, cancellationToken);

        var itens = paginaNotificacoes.Select(notificacao => new NotificacaoResumo(
            notificacao.Id,
            notificacao.Event,
            notificacao.Title,
            notificacao.Body,
            notificacao.ReadAt is not null,
            notificacao.ScheduledFor,
            notificacao.AppointmentId)).ToList();

        return Result<PagedList<NotificacaoResumo>>.Ok(
            new PagedList<NotificacaoResumo>(itens, paginaNotificacoes.TotalCount, pagina, tamanhoPagina));
    }
}
