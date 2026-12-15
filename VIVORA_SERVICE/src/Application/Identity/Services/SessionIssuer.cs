using Vivora.Domain.Identity;

using Vivora.Application.Identity.Policies;
using Vivora.Application.Identity.Security;
namespace Vivora.Application.Identity.Services;

/// <summary>
/// Mecanismo compartilhado de abertura de sessão (AC1 — sessão imediata no cadastro;
/// AC3 — sessão no login): emite o access JWT (claims mínimas — SEG-A03) e gera o refresh
/// opaco (SEG-A05). A entidade de refresh sai APENAS com o hash — o valor cru volta ao
/// caso de uso para a borda gravar no cookie HttpOnly; nunca é persistido nem logado.
/// </summary>
public sealed class SessionIssuer(
    IRefreshTokenGenerator refreshTokenGenerator,
    IAccessTokenIssuer accessTokenIssuer,
    TimeProvider timeProvider,
    SessionPolicy sessionPolicy)
{
    /// <summary>
    /// Abre uma sessão para a conta indicada: o token de refresh sai pronto para
    /// persistência (id v7 ordenado no tempo, janela da política) e o access JWT referencia
    /// essa sessão pelo jti (D11).
    /// </summary>
    public (IssuedAccessToken Access, RefreshToken RefreshToken, string RefreshTokenValue) OpenSession(
        Guid userId,
        string role)
    {
        var now = timeProvider.GetUtcNow();
        var refreshTokenValue = refreshTokenGenerator.Generate();

        var refreshToken = RefreshToken.Create(
            Guid.CreateVersion7(),
            userId,
            refreshTokenGenerator.Hash(refreshTokenValue),
            now,
            now + sessionPolicy.RefreshWindow);

        var accessToken = accessTokenIssuer.Issue(userId, role, refreshToken.Id);
        return (accessToken, refreshToken, refreshTokenValue);
    }
}
