namespace Vivora.Application.Identity.Commands;

/// <summary>
/// Comando de cadastro de paciente (AC1 / HU-002). A senha em claro entra aqui uma única
/// vez — o caso de uso a converte em hash BCrypt (SEG-A01) e nunca a persiste nem loga.
/// O e-mail é normalizado (trim + minúsculas) dentro do caso de uso; a borda só valida
/// formato (ADR-0008 regra 4).
/// </summary>
/// <param name="FullName">Nome completo do paciente (não vazio — validado na borda).</param>
/// <param name="Email">E-mail de entrada (formato validado na borda; normalizado aqui).</param>
/// <param name="Password">Senha em claro (10 a 128 caracteres — validado na borda).</param>
public sealed record RegisterPatientCommand(string FullName, string Email, string Password);
