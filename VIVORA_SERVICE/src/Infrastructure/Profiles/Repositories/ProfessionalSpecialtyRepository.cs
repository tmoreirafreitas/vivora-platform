using Microsoft.EntityFrameworkCore;
using Vivora.Application.Profiles.Repositories;
using Vivora.Domain.Profiles;
using Vivora.Infrastructure.Persistence;

namespace Vivora.Infrastructure.Profiles.Repositories;

/// <summary>
/// Persistência dos vínculos profissional ↔ especialidade (DER §1.5). A PK composta recusa o
/// par repetido no banco — rede de segurança além da deduplicação do caso de uso.
/// </summary>
internal sealed class ProfessionalSpecialtyRepository(VivoraDbContext context) : IProfessionalSpecialtyRepository
{
    public Task AddRangeAsync(IReadOnlyCollection<ProfessionalSpecialty> links, CancellationToken cancellationToken) =>
        context.Set<ProfessionalSpecialty>().AddRangeAsync(links, cancellationToken);

    public async Task<IReadOnlyList<ProfessionalSpecialty>> ListByProfessionalIdAsync(
        Guid professionalId, CancellationToken cancellationToken) =>
        await context.Set<ProfessionalSpecialty>()
            .Where(ps => ps.ProfessionalId == professionalId)
            .OrderBy(ps => ps.SpecialtyId)
            .ToListAsync(cancellationToken);

    public void RemoveRange(IReadOnlyCollection<ProfessionalSpecialty> links) =>
        context.Set<ProfessionalSpecialty>().RemoveRange(links);
}
