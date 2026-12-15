namespace Vivora.Api.Identity.Requests;

/// <summary>Corpo de solicitação de recuperação de acesso (AC5) — só o e-mail.</summary>
/// <param name="Email">E-mail da conta a recuperar.</param>
public sealed record RecuperacaoRequest(string? Email);

/// <summary>
/// Corpo de redefinição de senha (AC5): o token opaco do link + a senha nova + o e-mail da
/// conta. O token define a conta que muda (anti-sondagem SEG-A11/A13); o e-mail é o
/// partition do portão de tentativas da SEG-A12 (contas fecham por falhas recentes).
/// </summary>
/// <param name="Email">E-mail da conta (normalizado pelo caso de uso).</param>
/// <param name="Token">Valor cru do token de recuperação (o banco só conhece o hash).</param>
/// <param name="Senha">Nova senha (régua SEG-A16: 10–128 — igualdade com a atual é do caso de uso).</param>
public sealed record RedefinicaoRequest(string? Email, string? Token, string? Senha);
