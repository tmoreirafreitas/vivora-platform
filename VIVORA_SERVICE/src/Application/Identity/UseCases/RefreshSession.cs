using Vivora.Domain.Kernel;
using Vivora.Application.Kernel;
using System.Diagnostics;
using Microsoft.Extensions.Logging;

using Vivora.Application.Identity.Errors;
using Vivora.Application.Identity.Repositories;
using Vivora.Application.Identity.Responses;
using Vivora.Application.Identity.Security;
using Vivora.Application.Identity.Services;
namespace Vivora.Application.Identity.UseCases;

/// <summary>
/// Renovação de sessão (D11/SEG-A05–A08): o refresh opaco apresentado no cookie gira — o
/// elo apresentado é revogado e ligado ao novo pela cadeia de rotação (SEG-A06), e um novo
/// access JWT de claims mínimas é emitido na MESMA transação. Reapresentar um token já
/// revogado é tratado como roubo: a família inteira é revogada e um evento de segurança
/// registra o id da sessão + correlação W3C SEM o token (SEG-A07, Premissa VI). Token
/// ausente/desconhecido devolve o mesmo erro genérico (anti-sondagem); fora da janela de
/// 30 dias exige novo login (SEG-A08).
/// </summary>
public sealed class RefreshSession(
    IRefreshTokenRepository refreshTokenRepository,
    IUserRepository userRepository,
    IRefreshTokenGenerator refreshTokenGenerator,
    AccountRoleResolver roleResolver,
    SessionIssuer sessionIssuer,
    RefreshTokenChainRevoker chainRevoker,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider,
    ILogger<RefreshSession> logger)
{
    public async Task<Result<SessaoEmitida>> ExecuteAsync(
        string? refreshTokenValue,
        CancellationToken cancellationToken)
    {
        // Cookie ausente e hash inexistente fecham com o MESMO erro — a resposta não
        // revela se existe sessão para aquele valor (anti-sondagem).
        if (string.IsNullOrWhiteSpace(refreshTokenValue))
            return Result<SessaoEmitida>.Fail(IdentityErrors.SessaoInvalida);

        var apresentado = await refreshTokenRepository.GetByHashAsync(
            refreshTokenGenerator.Hash(refreshTokenValue),
            cancellationToken);

        if (apresentado is null)
            return Result<SessaoEmitida>.Fail(IdentityErrors.SessaoInvalida);

        // SEG-A07: token já consumido/revogado reaparecendo é assinatura de roubo —
        // derruba a família inteira e força novo login (o evento nunca cita o token).
        if (apresentado.IsRevoked)
        {
            var revogacao = await chainRevoker.RevogarApartirDeAsync(apresentado, cancellationToken);
            if (revogacao.IsFailure)
                return Result<SessaoEmitida>.Fail([.. revogacao.Errors]);

            LogReusoDeRefresh(apresentado.Id);
            return Result<SessaoEmitida>.Fail(IdentityErrors.SessaoReutilizada);
        }

        // SEG-A08: expiração é condição de tempo, não de estado — token ativo fora da
        // janela também exige novo login.
        if (apresentado.IsExpiredAt(timeProvider.GetUtcNow()))
            return Result<SessaoEmitida>.Fail(IdentityErrors.SessaoExpirada);

        var user = await userRepository.GetByIdAsync(apresentado.UserId, cancellationToken);
        if (user is null)
            return Result<SessaoEmitida>.Fail(IdentityErrors.SessaoInvalida);

        // M4: papel vem da tabela-âncora única da conta (patients ou professionals);
        // conta sem âncora é invariante violado (500) — mesmo tratamento do login.
        var papel = await roleResolver.ResolveAsync(user.Id, cancellationToken);

        // SEG-A06: rotação na mesma transação — o elo apresentado morre apontando para o
        // substituto (cadeia da família) e o novo nasce ativo com janela própria.
        var agora = timeProvider.GetUtcNow();
        var (access, substituto, substitutoValue) =
            sessionIssuer.OpenSession(user.Id, papel);

        apresentado.RotateTo(substituto, agora);
        await refreshTokenRepository.AddAsync(substituto, cancellationToken);

        var commit = await unitOfWork.CommitAsync(cancellationToken);
        if (commit.IsFailure)
            return Result<SessaoEmitida>.Fail([.. commit.Errors]);

        return Result<SessaoEmitida>.Ok(new SessaoEmitida(
            user.Id,
            user.FullName,
            user.Email,
            papel,
            access.Valor,
            access.ExpiresInSeconds,
            substitutoValue,
            substituto.ExpiresAt));
    }

    /// <summary>
    /// Evento de segurança do reuso (SEG-A07): id da sessão consumida + correlation id da
    /// requisição (ADR-0010) — NUNCA o valor do token (Premissa VI [B]). A correlação vem
    /// da atividade W3C aberta pelo middleware no início da requisição.
    /// </summary>
    private void LogReusoDeRefresh(Guid sessaoId)
    {
        var correlacao = Activity.Current is { } atividade ? atividade.TraceId.ToString() : "sem-correlacao";
        logger.LogWarning(
            "Segurança: reuso de token de atualização detectado — sessão {SessaoId} revogada em cascata (família). Correlação {Correlacao}.",
            sessaoId,
            correlacao);
    }
}
