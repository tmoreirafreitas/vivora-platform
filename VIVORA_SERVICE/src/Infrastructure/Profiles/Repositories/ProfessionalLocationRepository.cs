using Microsoft.EntityFrameworkCore;
using Vivora.Application.Profiles.Repositories;
using Vivora.Domain.Profiles;
using Vivora.Infrastructure.Persistence;

namespace Vivora.Infrastructure.Profiles.Repositories;

/// <summary>
/// Persistência de professional_locations (DER §1.6). A unicidade por profissional é do
/// banco (ux_professional_locations_professional): o caso de uso faz upsert pela leitura,
/// e a constraint é a rede para a corrida de duas edições.
/// </summary>
internal sealed class ProfessionalLocationRepository(VivoraDbContext context) : IProfessionalLocationRepository
{
    public Task<ProfessionalLocation?> GetByProfessionalIdAsync(
        Guid professionalId, CancellationToken cancellationToken) =>
        context.Set<ProfessionalLocation>()
            .FirstOrDefaultAsync(l => l.ProfessionalId == professionalId, cancellationToken);

    public Task AddAsync(ProfessionalLocation location, CancellationToken cancellationToken) =>
        context.Set<ProfessionalLocation>().AddAsync(location, cancellationToken).AsTask();
}
