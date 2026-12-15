using Vivora.Domain.Kernel;
using Vivora.Application.Kernel;
using Vivora.Application.Identity.Errors;
using Vivora.Application.Identity.Policies;
using Vivora.Application.Identity.Repositories;
using Vivora.Application.Identity.Security;
using Vivora.Application.Notifications.Repositories;
using Vivora.Domain.Identity;
using Vivora.Domain.Notifications;

namespace Vivora.Application.Identity.UseCases;

/// <summary>
/// AC5 — solicitação de recuperação de acesso (SEG-A11): e-mail inexistente e registrado
/// produzem exatamente a mesma resposta (o caso de uso simplesmente não emite token quando
/// não há conta). Quando há conta, a nova solicitação revoga as anteriores (marca UsedAt —
/// AC5) e emite um token opaco com janela ≤ 30min cujo HASH é o único valor persistido
/// (SEG-A13). A notificação de e-mail nasce na MESMA transação (ADR-0009 item 1/6 — outbox
/// sem broker) e seu conteúdo nunca carrega token nem link (SEG-L07/SEG-T03).
/// </summary>
public sealed class RequestPasswordRecovery(
    IUserRepository userRepository,
    IPasswordResetTokenRepository passwordResetTokenRepository,
    IPasswordResetTokenGenerator passwordResetTokenGenerator,
    INotificationRepository notificationRepository,
    IAccountFailureTracker accountFailureTracker,
    PasswordResetPolicy passwordResetPolicy,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider)
{
    public async Task<Result> ExecuteAsync(string email, CancellationToken cancellationToken)
    {
        // Normalização igual ao cadastro/login (AC1/AC3): a borda só valida formato.
        var emailNormalizado = email.Trim().ToLowerInvariant();
        var user = await userRepository.GetByEmailAsync(emailNormalizado, cancellationToken);

        // SEG-A12: a semente de recuperação também cabe no portão por conta — 5 falhas
        // recentes da conta seguram novas emissões (anti-assédio). E-mail inexistente não
        // tem histórico e recebe a resposta genérica de sempre (SEG-A11).
        if (user is not null && accountFailureTracker.BlockedRetryAfterSeconds(emailNormalizado) is int espera)
            return Result.Fail(IdentityErrors.LoginBloqueado(espera));

        if (user is null)
            return Result.Ok(); // SEG-A11: resposta idêntica — nenhuma emissão, nenhuma dica.

        var agora = timeProvider.GetUtcNow();

        // AC5: uma solicitação por vez — as abertas anteriores perdem a validade.
        // A lista é paginada (Premissa V, padrão 10): varre todas as páginas — o
        // consumo só chega ao banco no commit, então as páginas seguintes seguem
        // lendo as linhas ainda abertas em ordem determinística.
        const int tamanhoPagina = 10;
        for (var pagina = 1; ; pagina++)
        {
            var abertos = await passwordResetTokenRepository.GetOpenByUserIdAsync(
                user.Id, pagina, tamanhoPagina, cancellationToken);
            foreach (var anterior in abertos)
                anterior.InvalidateAt(agora);
            if (!abertos.HasNextPage)
                break;
        }

        var valor = passwordResetTokenGenerator.Generate();
        await passwordResetTokenRepository.AddAsync(PasswordResetToken.Create(
            Guid.CreateVersion7(),
            user.Id,
            passwordResetTokenGenerator.Hash(valor),
            agora,
            agora + passwordResetPolicy.Window), cancellationToken);

        // ADR-0009 item 1/6: a notificação de e-mail nasce JUNTO do token — um só commit.
        // O valor cru do link vive só no payload do outbox (ADR-0007 item 6: a tabela de
        // tokens guarda apenas hash) e expira junto do token.
        await notificationRepository.AddAsync(
            Notification.ParaRecuperacaoDeAcesso(Guid.CreateVersion7(), user.Id, agora, valor),
            cancellationToken);

        return await unitOfWork.CommitAsync(cancellationToken);
    }
}
