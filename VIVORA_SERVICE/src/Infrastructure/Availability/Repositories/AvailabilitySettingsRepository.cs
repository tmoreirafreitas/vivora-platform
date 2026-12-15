using Microsoft.EntityFrameworkCore;
using Vivora.Application.Availability.Repositories;
using Vivora.Domain.Availability;
using Vivora.Infrastructure.Persistence;

namespace Vivora.Infrastructure.Availability.Repositories;

/// <summary>
/// Persistência de availability_settings (DER §2.1). 1:1 por construção (PK compartilhada):
/// o caso de uso faz upsert pela leitura, a PK é a rede do banco para a corrida.
/// </summary>
internal sealed class AvailabilitySettingsRepository(VivoraDbContext context) : IAvailabilitySettingsRepository
{
    public Task<AvailabilitySettings?> GetByProfessionalIdAsync(
        Guid professionalId, CancellationToken cancellationToken) =>
        context.Set<AvailabilitySettings>()
            .FirstOrDefaultAsync(s => s.ProfessionalId == professionalId, cancellationToken);

    public Task AddAsync(AvailabilitySettings settings, CancellationToken cancellationToken) =>
        context.Set<AvailabilitySettings>().AddAsync(settings, cancellationToken).AsTask();
}
