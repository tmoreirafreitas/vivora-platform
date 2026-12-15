namespace Vivora.Api.Identity.Requests;

/// <summary>
/// Pedido de entrada na plataforma (AC3/AC4 / HU-002): e-mail e senha em claro. A validação
/// de formato é FluentValidation na borda (ADR-0008 regra 4) — a senha NÃO passa pela régua
/// de tamanho do cadastro (contas antigas continuam entrando; a política de senha é do
/// cadastro, não do login). A falha de credencial é UM erro genérico do caso de uso
/// (credenciais-invalidas) — a borda nunca distingue conta inexistente de senha errada.
/// </summary>
/// <param name="Email">E-mail (formato válido; espaços nas extremidades são tolerados).</param>
/// <param name="Senha">Senha em claro (não vazia).</param>
public sealed record LoginRequest(string Email, string Senha);
