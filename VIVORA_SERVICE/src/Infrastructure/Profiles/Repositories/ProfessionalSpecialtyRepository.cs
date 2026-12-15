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
    public Task AddAsync(ProfessionalSpecialty link, CancellationToken cancellationToken) =>
        context.Set<ProfessionalSpecialty>().AddAsync(link, cancellationToken).AsTask();

    public async Task<IReadOnlyList<ProfessionalSpecialty>> ListByProfessionalIdAsync(
        Guid professionalId, CancellationToken cancellationToken) =>
        await context.Set<ProfessionalSpecialty>()
            .Where(ps => ps.ProfessionalId == professionalId)
            .OrderBy(ps => ps.SpecialtyId)
            .ToListAsync(cancellationToken);

    public Task RemoveAsync(ProfessionalSpecialty link, CancellationToken cancellationToken)
    {
        context.Set<ProfessionalSpecialty>().Remove(link);
        return Task.CompletedTask;
    }
}
