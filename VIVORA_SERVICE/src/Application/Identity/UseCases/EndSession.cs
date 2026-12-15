
using Vivora.Domain.Kernel;
using Vivora.Application.Identity.Repositories;
using Vivora.Application.Identity.Security;
using Vivora.Application.Identity.Services;
namespace Vivora.Application.Identity.UseCases;

/// <summary>
/// Logout real no servidor (SEG-A09): a unidade revogável é a sessão de refresh no banco —
/// o endpoint funciona mesmo com o access JWT expirado porque não depende dele. A revogação
/// derruba a cadeia da sessão (o elo apresentado e seus substitutos). Idempotente: sem
/// cookie, valor desconhecido ou token já revogado devolvem o mesmo sucesso — nenhuma
/// resposta revela estado prévio (anti-sondagem).
/// </summary>
public sealed class EndSession(
    IRefreshTokenRepository refreshTokenRepository,
    IRefreshTokenGenerator refreshTokenGenerator,
    RefreshTokenChainRevoker chainRevoker)
{
    public async Task<Result> ExecuteAsync(string? refreshTokenValue, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(refreshTokenValue))
            return Result.Ok();

        var token = await refreshTokenRepository.GetByHashAsync(
            refreshTokenGenerator.Hash(refreshTokenValue),
            cancellationToken);

        if (token is null || token.IsRevoked)
            return Result.Ok();

        return await chainRevoker.RevogarApartirDeAsync(token, cancellationToken);
    }
}
