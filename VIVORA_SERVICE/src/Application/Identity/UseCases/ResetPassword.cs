
using Vivora.Domain.Kernel;
using Vivora.Application.Kernel;
using Vivora.Application.Identity.Errors;
using Vivora.Application.Identity.Repositories;
using Vivora.Application.Identity.Security;
namespace Vivora.Application.Identity.UseCases;

/// <summary>
/// AC5 — redefinição de senha com token de recuperação: o token é resolvido pelo hash e
/// precisa estar aberto e na janela (uso único + ≤ 30min — SEG-A13); qualquer desvio
/// (desconhecido, usado, expirado, forjado) fecha com o MESMO erro genérico
/// <c>token-invalido</c> (anti-sondagem). A recusa SEG-A14 (senha igual à atual) não
/// consome o token. Ao concluir, a senha nova é lavrada e TODAS as sessões da conta são
/// revogadas no servidor na mesma transação (SEG-A10 — quem roubou a senha perde o acesso).
/// </summary>
public sealed class ResetPassword(
    IPasswordResetTokenRepository passwordResetTokenRepository,
    IPasswordResetTokenGenerator passwordResetTokenGenerator,
    IUserRepository userRepository,
    IRefreshTokenRepository refreshTokenRepository,
    IPasswordHasher passwordHasher,
    IAccountFailureTracker accountFailureTracker,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider)
{
    public async Task<Result> ExecuteAsync(
        string email,
        string tokenValue,
        string novaSenha,
        CancellationToken cancellationToken)
    {
        // SEG-A12: o portão por conta também segura a redefinição — 5 falhas recentes da
        // conta (senha errada e/ou token inválido) fecham novas tentativas temporariamente.
        var emailNormalizado = email.Trim().ToLowerInvariant();
        if (accountFailureTracker.BlockedRetryAfterSeconds(emailNormalizado) is int espera)
            return Result.Fail(IdentityErrors.LoginBloqueado(espera));

        if (string.IsNullOrWhiteSpace(tokenValue))
            return Result.Fail(IdentityErrors.TokenInvalido);

        // A busca é sempre pelo hash — o valor cru nunca toca o banco (SEG-A13).
        var token = await passwordResetTokenRepository.GetByHashAsync(
            passwordResetTokenGenerator.Hash(tokenValue),
            cancellationToken);

        var agora = timeProvider.GetUtcNow();
        if (token is null || !token.IsAvailableAt(agora))
        {
            // Segurar a conta após tentativas erradas contra o link é o objetivo do
            // portão (SEG-A12); o hash opaco já torna a adivinhação inviável.
            accountFailureTracker.RecordFailure(emailNormalizado);
            return Result.Fail(IdentityErrors.TokenInvalido);
        }

        // O token define a conta — quem o apresenta não muda o alvo (sem enumeração).
        var user = await userRepository.GetByIdAsync(token.UserId, cancellationToken);
        if (user is null)
            throw new InvariantViolationException(
                $"O token de recuperação {token.Id} aponta para conta inexistente (invariante FK).");

        // SEG-A14: recusa ANTES de consumir o uso único — o usuário corrige no mesmo fluxo.
        if (passwordHasher.Verify(novaSenha, user.PasswordHash))
            return Result.Fail(IdentityErrors.SenhaIgualAtual);

        user.ChangePasswordHash(passwordHasher.Hash(novaSenha));
        token.ConsumeAt(agora);

        // SEG-A10: concluir a redefinição derruba todas as sessões ativas da conta.
        // A lista é paginada (Premissa V, padrão 10): varre todas as páginas — a
        // revogação só chega ao banco no commit, então as páginas seguintes seguem
        // lendo as linhas ainda abertas em ordem determinística.
        const int tamanhoPagina = 10;
        for (var pagina = 1; ; pagina++)
        {
            var sessoes = await refreshTokenRepository.GetOpenByUserIdAsync(
                user.Id, pagina, tamanhoPagina, cancellationToken);
            foreach (var sessao in sessoes)
                sessao.RevokeAt(agora);
            if (!sessoes.HasNextPage)
                break;
        }

        // Redefinição concluída reabre o portão da conta (o acesso foi recuperado).
        var commit = await unitOfWork.CommitAsync(cancellationToken);
        if (commit.IsSuccess)
            accountFailureTracker.Reset(emailNormalizado);
        return commit;
    }
}
