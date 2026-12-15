namespace Vivora.Application.Identity.Security;

/// <summary>
/// Gerador do token de recuperação de senha (AC5/SEG-A13): valor opaco de alta entropia
/// (CSPRNG) — só o hash é persistido em password_reset_tokens.token_hash. Mesma família de
/// mecanismo do refresh token; interface separada porque os contratos de vida (janela,
/// uso único, entrega por e-mail) são diferentes.
/// </summary>
public interface IPasswordResetTokenGenerator
{
    string Generate();

    string Hash(string token);
}
