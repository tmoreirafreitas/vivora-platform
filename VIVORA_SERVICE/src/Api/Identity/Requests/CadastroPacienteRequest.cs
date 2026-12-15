namespace Vivora.Api.Identity.Requests;

/// <summary>
/// Pedido de cadastro de paciente (AC1 / HU-002): nome, e-mail e senha em claro. A
/// validação de formato é FluentValidation na borda (ADR-0008 regra 4) — o caso de uso
/// não revalida formato; a normalização do e-mail (trim + minúsculas) é do caso de uso.
/// </summary>
/// <param name="Nome">Nome completo (não vazio, nem apenas espaços).</param>
/// <param name="Email">E-mail (formato válido; espaços nas extremidades são tolerados).</param>
/// <param name="Senha">Senha em claro (10 a 128 caracteres).</param>
public sealed record CadastroPacienteRequest(string Nome, string Email, string Senha);
