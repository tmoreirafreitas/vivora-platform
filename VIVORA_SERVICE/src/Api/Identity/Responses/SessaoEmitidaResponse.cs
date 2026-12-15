namespace Vivora.Api.Identity.Responses;

/// <summary>
/// Corpo da resposta de sessão (AC1 — cadastro imediato; AC3 — login e renovação): access
/// JWT + tipo Bearer + expiração em segundos + resumo do usuário. O refresh token cru NÃO
/// vai no corpo — só em cookie HttpOnly + Secure + SameSite=Strict (D11/SEG-A06); o corpo
/// JSON não expõe o token de atualização a script nem a interceptadores de resposta.
/// </summary>
/// <param name="AccessToken">Access JWT serializado (claims mínimas — SEG-A03).</param>
/// <param name="TokenType">Tipo fixo do esquema de autorização: Bearer.</param>
/// <param name="ExpiresIn">Segundos até a expiração do access (≤ 15 minutos — SEG-A03).</param>
/// <param name="Usuario">Resumo do usuário autenticado.</param>
public sealed record SessaoEmitidaResponse(
    string AccessToken,
    string TokenType,
    int ExpiresIn,
    UsuarioResumo Usuario);

/// <summary>
/// Resumo do usuário para a borda (AC1/AC3): id, nome, e-mail normalizado e papel — os
/// mesmos dados que o caso de uso devolve; nada além (o token não carrega e-mail/nome e o
/// corpo não precisa repetir o que o JWT já assinou).
/// </summary>
public sealed record UsuarioResumo(Guid Id, string Nome, string Email, string Papel);
