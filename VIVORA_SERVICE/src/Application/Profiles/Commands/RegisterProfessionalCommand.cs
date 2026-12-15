namespace Vivora.Application.Profiles.Commands;

/// <summary>
/// Comando de cadastro de profissional (AC1 / HU-003). A senha em claro entra aqui uma única
/// vez — o provisionamento a converte em hash BCrypt e nunca a persiste nem loga. O e-mail é
/// normalizado (trim + minúsculas) no caso de uso; a borda só valida formato (ADR-0008
/// regra 4). Nome do conselho e registro são texto livre não vazio (sem validação de formato
/// nesta HU — sugestão da história; unicidade é a pendência P2 do DER).
/// </summary>
/// <param name="FullName">Nome completo (não vazio — validado na borda).</param>
/// <param name="Email">E-mail de entrada (formato validado na borda; normalizado no caso de uso).</param>
/// <param name="Password">Senha em claro (10 a 128 caracteres — validado na borda).</param>
/// <param name="CouncilName">Nome do conselho de classe (ex.: CRM, CRP — não vazio).</param>
/// <param name="CouncilRegistration">Número do registro no conselho (não vazio, formato livre).</param>
/// <param name="SpecialtyIds">Especialidades do catálogo fixo que atende (ao menos uma; existência e vigência validadas no caso de uso).</param>
public sealed record RegisterProfessionalCommand(
    string FullName,
    string Email,
    string Password,
    string CouncilName,
    string CouncilRegistration,
    IReadOnlyList<Guid> SpecialtyIds);
