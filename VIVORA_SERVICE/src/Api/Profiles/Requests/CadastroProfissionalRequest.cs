namespace Vivora.Api.Profiles.Requests;

/// <summary>
/// Pedido de cadastro de profissional (AC1–AC3 / HU-003): dados pessoais e senha em claro,
/// nome e registro no conselho, e os ids das especialidades escolhidas no catálogo fixo. A
/// validação de formato é FluentValidation na borda (ADR-0008 regra 4) — o caso de uso não
/// revalida formato; a normalização do e-mail (trim + minúsculas) é do caso de uso. Existência
/// e vigência das especialidades são regra de negócio do caso de uso (ProfilesErrors).
/// </summary>
/// <param name="Nome">Nome completo (não vazio, nem apenas espaços).</param>
/// <param name="Email">E-mail (formato válido; espaços nas extremidades tolerados).</param>
/// <param name="Senha">Senha em claro (10 a 128 caracteres).</param>
/// <param name="NomeConselho">Nome do conselho de classe (não vazio; ex.: CRM, CRP).</param>
/// <param name="RegistroConselho">Registro no conselho (não vazio; formato livre nesta HU).</param>
/// <param name="Especialidades">Ids das especialidades do catálogo (ao menos um).</param>
public sealed record CadastroProfissionalRequest(
    string Nome,
    string Email,
    string Senha,
    string NomeConselho,
    string RegistroConselho,
    IReadOnlyList<Guid>? Especialidades);
