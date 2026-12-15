namespace Vivora.Application.Identity.Responses;

/// <summary>
/// Sessão aberta devolvida pelos casos de uso de identidade (AC1 — sessão imediata no
/// cadastro; AC3 — sessão no login): o access JWT segue para o corpo da resposta e o
/// refresh opaco é gravado pela borda em cookie HttpOnly + Secure + SameSite=Strict
/// (D11/SEG-A06). O valor cru do refresh existe apenas aqui — nunca é persistido nem
/// logado (SEG-A05).
/// </summary>
/// <param name="UsuarioId">Id da conta criada ou autenticada.</param>
/// <param name="Nome">Nome completo gravado (normalização do nome é só do e-mail — AC1).</param>
/// <param name="Email">E-mail normalizado (trim + minúsculas).</param>
/// <param name="Papel">Papel declarado pela tabela-âncora (M4).</param>
/// <param name="AccessToken">Access JWT serializado (claims mínimas — SEG-A03).</param>
/// <param name="ExpiresIn">Segundos até a expiração do access (≤ 15 minutos — SEG-A03).</param>
/// <param name="RefreshTokenValue">Valor cru do refresh — só para o cookie da borda.</param>
/// <param name="RefreshTokenExpiresAt">Fim da janela do refresh (SEG-A08).</param>
public sealed record SessaoEmitida(
    Guid UsuarioId,
    string Nome,
    string Email,
    string Papel,
    string AccessToken,
    int ExpiresIn,
    string RefreshTokenValue,
    DateTimeOffset RefreshTokenExpiresAt);
