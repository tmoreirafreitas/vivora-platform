namespace Vivora.Application.Identity.Security;

/// <summary>
/// Access JWT emitido (SEG-A03): valor serializado + tempo de expiração em segundos para o
/// corpo da resposta de sessão.
/// </summary>
/// <param name="Valor">Token JWT serializado.</param>
/// <param name="ExpiresInSeconds">Segundos até a expiração (≤ 15 minutos — SEG-A03).</param>
public sealed record IssuedAccessToken(string Valor, int ExpiresInSeconds);

/// <summary>
/// Emissão do access JWT (SEG-A03/A04): claims MÍNIMAS {sub, role, jti, exp, iss, aud} —
/// nunca e-mail nem nome no token (o contrato exato de claims é verificado por teste de
/// integração). A chave de assinatura (≥ 256 bits) e a política de duração vêm da
/// configuração validada na composição (SEG-C03).
/// </summary>
public interface IAccessTokenIssuer
{
    /// <summary>
    /// Emite o access para a sessão indicada.
    /// </summary>
    /// <param name="userId">Id da conta (claim sub).</param>
    /// <param name="role">Papel declarado pela tabela-âncora (claim role — M4).</param>
    /// <param name="sessionId">Id da sessão de refresh (claim jti — D11).</param>
    IssuedAccessToken Issue(Guid userId, string role, Guid sessionId);
}
