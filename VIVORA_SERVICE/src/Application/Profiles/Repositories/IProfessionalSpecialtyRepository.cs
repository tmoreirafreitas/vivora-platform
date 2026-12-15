using Vivora.Domain.Profiles;

namespace Vivora.Application.Profiles.Repositories;

/// <summary>
/// Vínculos profissional ↔ especialidade do catálogo (DER §1.5): declarados no cadastro
/// (HU-003) e mantidos no perfil (HU-004) — as mesmas linhas, uma única vez.
/// </summary>
public interface IProfessionalSpecialtyRepository
{
    Task AddAsync(ProfessionalSpecialty link, CancellationToken cancellationToken);

    /// <summary>
    /// Vínculos atuais do profissional, com tracking: servem à leitura do perfil e à
    /// substituição do conjunto na edição (remover os que saíram, adicionar os que entraram).
    /// </summary>
    Task<IReadOnlyList<ProfessionalSpecialty>> ListByProfessionalIdAsync(
        Guid professionalId, CancellationToken cancellationToken);

    Task RemoveAsync(ProfessionalSpecialty link, CancellationToken cancellationToken);
}
