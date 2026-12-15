namespace Vivora.Application.Identity.Commands;

/// <summary>
/// Comando de autenticação (AC3/AC4 / HU-002): e-mail e senha em claro — a senha é
/// verificada contra o hash BCrypt gravado e nunca persistida nem logada (SEG-A01). O
/// e-mail é normalizado (trim + minúsculas) dentro do caso de uso, igual ao cadastro.
/// </summary>
/// <param name="Email">E-mail de entrada (formato validado na borda; normalizado aqui).</param>
/// <param name="Senha">Senha em claro (não vazia — validada na borda).</param>
public sealed record AuthenticateCommand(string Email, string Password);
